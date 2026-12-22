// The six default alert rules of a deployed app (ADR 0012), their action group, and the Logic App that
// relays an alert to GitHub as a repository_dispatch. AddAlerts deploys it from the AppHost.

@description('The Application Insights resource the rules watch.')
param applicationInsightsName string

@description('The repository the relay dispatches to, as owner/name.')
param githubRepository string

@description('A token that may call repository_dispatch on githubRepository.')
@secure()
param githubToken string

@description('The share of 5xx responses, in percent, above which Failed requests fires.')
param failedRequestPercent string = '5' // a string, because an Aspire parameter is one

@description('The exceptions in five minutes above which Exceptions fires.')
param exceptionCount string = '10' // a string, because an Aspire parameter is one

@description('The 95th percentile of request time, in milliseconds, above which Latency fires.')
param p95LatencyMs string = '1000' // a string, because an Aspire parameter is one

@description('The GB a day Application Insights ingests before it stops, so a flood of telemetry cannot run up the bill.')
param dailyCapGb string = '1' // a string, because an Aspire parameter is one

@description('The public /health URL of every service Availability checks.')
param healthUrls array = []

param location string = resourceGroup().location

@description('The region of the Application Insights resource; Aspire deploys it in the resource group\'s.')
param insightsLocation string = location

var dispatchEvent = 'azure-alert'

resource insights 'Microsoft.Insights/components@2020-02-02' existing = {
  name: applicationInsightsName
}

// The Application Insights daily cap, beside the workspace's: whichever is reached first stops ingestion,
// and the Telemetry rule reports it.
resource dailyCap 'Microsoft.Insights/components/pricingPlans@2017-10-01' = {
  parent: insights
  name: 'current'
  properties: {
    planType: 'Basic'
    cap: json(dailyCapGb)
    warningThreshold: 90
    stopSendNotificationWhenHitCap: false
  }
}

// An action group's webhook cannot carry a GitHub token, so this relay holds it.
resource relay 'Microsoft.Logic/workflows@2019-05-01' = {
  name: '${applicationInsightsName}-alert-relay'
  location: location
  properties: {
    state: 'Enabled'
    parameters: {
      githubToken: { value: githubToken }
    }
    definition: {
      '$schema': 'https://schema.management.azure.com/providers/Microsoft.Logic/schemas/2016-06-01/workflowdefinition.json#'
      contentVersion: '1.0.0.0'
      parameters: {
        githubToken: { type: 'securestring' }
      }
      triggers: {
        alert: {
          type: 'Request'
          kind: 'Http'
          inputs: { schema: {} }
        }
      }
      actions: {
        dispatch: {
          type: 'Http'
          runtimeConfiguration: {
            secureData: { properties: ['inputs'] } // keeps the token out of the run history
          }
          inputs: {
            method: 'POST'
            uri: 'https://api.github.com/repos/${githubRepository}/dispatches'
            headers: {
              Accept: 'application/vnd.github+json'
              Authorization: 'Bearer @{parameters(\'githubToken\')}'
              'X-GitHub-Api-Version': '2022-11-28'
            }
            body: {
              event_type: dispatchEvent
              client_payload: '@triggerBody()'
            }
          }
        }
      }
    }
  }
}

resource actionGroup 'Microsoft.Insights/actionGroups@2023-01-01' = {
  name: '${applicationInsightsName}-alerts'
  location: 'global'
  properties: {
    groupShortName: 'app-alerts'
    enabled: true
    logicAppReceivers: [
      {
        name: 'github'
        resourceId: relay.id
        callbackUrl: listCallbackUrl('${relay.id}/triggers/alert', '2019-05-01').value
        useCommonAlertSchema: true
      }
    ]
  }
}

var actions = {
  actionGroups: [actionGroup.id]
}

// A log search rule over the Application Insights tables, evaluated every five minutes.
var logRules = [
  {
    name: 'failed-requests'
    description: 'The share of 5xx responses passes its limit.'
    query: 'requests | summarize failed = countif(toint(resultCode) >= 500), total = count() | where total > 0 and 100.0 * failed / total > ${int(failedRequestPercent)}'
  }
  {
    name: 'latency'
    description: 'The 95th percentile of request time passes its limit.'
    query: 'requests | summarize p95 = percentile(duration, 95) | where p95 > ${int(p95LatencyMs)}'
  }
  {
    name: 'background-work'
    description: 'An outbox row is given up.'
    query: 'traces | where message has "gave up on outbox message"'
  }
  {
    name: 'telemetry'
    description: 'The daily cap is reached, or ingestion is throttled.'
    query: '_LogOperation | where Category == "Ingestion" | where Operation has_any ("Data collection stopped", "Ingestion rate")'
  }
]

resource logAlerts 'Microsoft.Insights/scheduledQueryRules@2023-12-01' = [for rule in logRules: {
  name: '${applicationInsightsName}-${rule.name}'
  location: location
  properties: {
    description: rule.description
    severity: 2
    enabled: true
    scopes: [rule.name == 'telemetry' ? insights.properties.WorkspaceResourceId : insights.id]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT5M'
    criteria: {
      allOf: [
        {
          query: rule.query
          timeAggregation: 'Count'
          operator: 'GreaterThan'
          threshold: 0
          failingPeriods: {
            numberOfEvaluationPeriods: 1
            minFailingPeriodsToAlert: 1
          }
        }
      ]
    }
    autoMitigate: true
    actions: actions
  }
}]

resource exceptions 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${applicationInsightsName}-exceptions'
  location: 'global'
  properties: {
    description: 'The exception count passes its limit.'
    severity: 2
    enabled: true
    scopes: [insights.id]
    evaluationFrequency: 'PT1M'
    windowSize: 'PT5M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          criterionType: 'StaticThresholdCriterion'
          name: 'exceptions'
          metricName: 'exceptions/count'
          metricNamespace: 'microsoft.insights/components'
          operator: 'GreaterThan'
          threshold: int(exceptionCount)
          timeAggregation: 'Count'
        }
      ]
    }
    autoMitigate: true
    actions: [for group in actions.actionGroups: { actionGroupId: group }]
  }
}

// Availability: a standard test per /health URL, from three locations, every five minutes.
resource healthTests 'Microsoft.Insights/webtests@2022-06-15' = [for (url, i) in healthUrls: {
  name: '${applicationInsightsName}-health-${i}'
  location: insightsLocation // a web test lives in its Application Insights resource's region
  tags: {
    'hidden-link:${insights.id}': 'Resource'
  }
  kind: 'standard'
  properties: {
    SyntheticMonitorId: '${applicationInsightsName}-health-${i}'
    Name: 'health ${url}'
    Enabled: true
    Frequency: 300
    Timeout: 30
    Kind: 'standard'
    RetryEnabled: true
    Locations: [
      { Id: 'emea-nl-ams-azr' }
      { Id: 'emea-gb-db3-azr' }
      { Id: 'us-va-ash-azr' }
    ]
    Request: {
      RequestUrl: url
      HttpVerb: 'GET'
    }
    ValidationRules: {
      ExpectedHttpStatusCode: 200
      SSLCheck: false
    }
  }
}]

resource availability 'Microsoft.Insights/metricAlerts@2018-03-01' = [for (url, i) in healthUrls: {
  name: '${applicationInsightsName}-availability-${i}'
  location: 'global'
  properties: {
    description: 'The /health endpoint ${url} fails for several minutes.'
    severity: 1
    enabled: true
    scopes: [healthTests[i].id, insights.id]
    evaluationFrequency: 'PT1M'
    windowSize: 'PT5M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.WebtestLocationAvailabilityCriteria'
      webTestId: healthTests[i].id
      componentId: insights.id
      failedLocationCount: 2
    }
    autoMitigate: true
    actions: [for group in actions.actionGroups: { actionGroupId: group }]
  }
}]
