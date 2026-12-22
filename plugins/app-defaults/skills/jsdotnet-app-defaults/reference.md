# jsdotnet-app-defaults reference

The catalog the `jsdotnet-app-defaults` skill works over. `defaults/index.json` is the source;
`list_guides` returns the live list.

## Tools

| Tool | Returns |
|---|---|
| `list_guides` | Every document: id, title, description, category, path, tags |
| `list_guides_by_type(category)` | The documents of one category |
| `search_guides(query)` | Documents whose id, title or description match the text |
| `search_guides_by_tag(tag)` | Documents carrying the tag |
| `get_guide(id)` | One document's full markdown |
| `get_usage_logs(count)` | The latest tool calls this server process recorded |

Every document is also a resource at `defaults://<path without .md>`, for example
`defaults://arc42/adr/0004-solution-structure`.

## Prompts

| Prompt | Workflow |
|---|---|
| `new-app`, `review-against-defaults`, `propose-adr` | The server's own workflows |
| `c4-containers`, `c4-components`, `c4-code` | The C4 skills, served whole; each file is also a resource at `skill://<name>/<file>` |

## Categories

| Category | Holds |
|---|---|
| `adrs` | ADRs `0001`–`0019` and `09-architecture-decisions`, which indexes them |
| `designs` | arc42 chapters `02-constraints`, `04-solution-strategy`, `07-deployment-view`, `08-crosscutting-concepts` |
| `structures` | `05-building-block-view`, which lists the building blocks and maps each part an app writes to its ADR or chapter, and the blocks `results`, `domain-rules`, `validation`, `handler-pipeline`, `c4-generator` and `pipeline` |
| `ai` | `agent-skill-authoring`, `copilot-instruction-file-setup` |
| `config` | `config-mcp-json`, `config-github-app-yml` |
| `tech` | `technology-graph`, `shared`, `backend`, `desktop-and-phone`, `web`, `testing`, `tooling` |

## Where to start

| Question | Call |
|---|---|
| Solution, module or test layout | `get_guide("0004-solution-structure")` |
| Which packages and parts an app takes or writes | `get_guide("05-building-block-view")`, then the page it maps the part to |
| Platform, build policy | `get_guide("0001-platform-and-build")` |
| Packages, lock files, `Directory.Build.props` | `get_guide("0002-package-management")` |
| Scripts | `get_guide("0015-scripts")` |
| Aspire, configuration, secrets, IaC | `get_guide("0003-aspire-configuration-and-infrastructure")` |
| Logging, tracing, alerts | `get_guide("0012-observability")` |
| Retries, timeouts, circuit breakers | `get_guide("0013-resilience")` |
| EF Core, migrations, transactions, `IReadOnly<T>` queries | `get_guide("0005-persistence")` |
| Domain and integration events, the optional outbox, change notices to screens | `get_guide("0008-messaging")` |
| Handlers, `Result<T>`, time | `get_guide("0007-application-layer")` |
| Decorators, validating a command, command and query rules | `get_guide("handler-pipeline")` |
| Unit of work, domain event handlers, the outbox and `[Durable]` | `get_guide("unit-of-work-and-outbox")` |
| The `Result` cases, errors to a status | `get_guide("results")` |
| Aggregates, named rules, value objects | `get_guide("0006-domain-layer")` (an immutable trial: `0006a-immutable-domain-layer`), `get_guide("domain-rules")`, then the domain model in `08-crosscutting-concepts` |
| HTTP endpoints, Problem Details | `get_guide("0009-http-api")` |
| Authentication, authorization, audit | `get_guide("0011-security")` |
| Frontend | `get_guide("0010-frontend")` |
| Test stack | `get_guide("0014-testing")` |
| An MCP server in an app | `get_guide("0016-setting-up-mcp")` |
| Agents inside an app | `get_guide("0017-agents-in-applications")` |
| Instruction files, `.mcp.json` | `get_guide("copilot-instruction-file-setup")` |
| Caching, flags, idempotency, code style | `get_guide("08-crosscutting-concepts")` |

## Common tags

- Architecture: `modular-monolith`, `feature-slices`, `cqrs`, `handler-pipeline`, `ddd`, `domain-model`, `building-blocks`
- API and data: `minimal-api`, `openapi`, `problem-details`, `validation`, `ef-core`, `migrations`, `unit-of-work`, `outbox`
- Platform: `aspire`, `apphost`, `service-defaults`, `configuration`, `secrets`, `deployment`
- Quality: `testing`, `playwright`, `opentelemetry`, `logging`, `resilience`, `security`, `zero-trust`
- Agents: `mcp`, `skills`, `agents-md`, `instructions`
