---
title: "ADR 0012: Agents in Applications"
date: 2026-11-19
status: Accepted
tags: [agents, ai, agent-framework, microsoft-extensions-ai, foundry, a2a, human-in-the-loop, evaluation, red-team, opentelemetry, genai, aspire, adr]
---
# ADR 0012: Agents in Applications

An agent in an app is built on Microsoft Agent Framework, gets its models from Foundry behind one
adapter, and acts only through the app's own tools and handlers.

## Why

- Agent behaviour built straight on a model SDK ties domain code to one provider.
- An agent that reaches data around the app's own handlers goes around its rules too.
- As a feature slice like any other, an agent is tested, observed and secured the same way.

## Rejected

| Alternative | Why it lost |
|---|---|
| A model SDK in application code | Another model or provider becomes a rewrite |
| Tools that read the database directly | They skip validation, authorization and audit |
| A Foundry hosted agent by default | A second deployment, worth it only for its own scale, lifetime or security boundary |

## Consequences

- Foundry becomes an Azure dependency for any app with agents.
- Evaluation sets and baselines are extra test data to maintain, and runs cost tokens.
- Confirmations add a round trip to every side-effecting agent action.

## How to apply

**Framework and models.** Agents use Microsoft Agent Framework on `Microsoft.Extensions.AI`.
Application code depends on `IChatClient` and `AIAgent`, never on a model SDK. Models come
from Microsoft Foundry behind one adapter project, `{Product}.Infrastructure.Foundry`, with a
stub chat client for tests.

**Hosting.** An agent runs in-process in the Api host of the module that owns its data, and
deploys with it. A Foundry hosted agent is used only when the app's own ADR says why (its own
scale, lifetime or security boundary).

**Tools.** An agent's tools are only the app's own MCP tools (ADR 0011) or in-process
functions that call CQRS handlers, so a call goes through the same
[handler pipeline](../building-blocks/handler-pipeline.md) (ADR 0006). Every tool result is untrusted input.

**Between agents.** A2A between agents in separate deployables; Agent Framework workflows
inside one process.

**Human in the loop.** An action with side effects needs the user's confirmation, through an
MCP `input_required` round trip or an Agent Framework approval step.

**Identity.** The agent proves its own identity and acts on behalf of the user (ADR 0011).

**Observability.** Agent Framework and `Microsoft.Extensions.AI` emit OpenTelemetry GenAI
spans to the Aspire dashboard (ADR 0004); token usage is a metric per agent.

**Evaluation.** Each agent has an evaluation set in `tests/`. CI runs it and compares the
scores with a stored baseline; a regression fails the build. A red-team configuration runs
before release.

**Aspire.** The AppHost declares the Foundry resources (ADR 0002). Services use the Aspire
client packages `Aspire.Azure.AI.Projects` (`AddAzureAIProjectClient`) and
`Aspire.Azure.AI.Extensions.OpenAI`; the discontinued `Aspire.Azure.AI.OpenAI` and
`Aspire.Azure.AI.Inference` are not used.

### Further reading

- [Microsoft Agent Framework](https://github.com/microsoft/agent-framework)
- [Microsoft.Extensions.AI](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai)
- [A2A protocol](https://a2a-protocol.org/)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-11-19 | Microsoft Agent Framework with Foundry behind one adapter. | Agents were tied to one model SDK. |
