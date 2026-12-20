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
`defaults://arc42/adr/0003-solution-structure`.

## Prompts

| Prompt | Workflow |
|---|---|
| `new-app`, `review-against-defaults`, `propose-adr` | The server's own workflows |
| `c4-containers`, `c4-components`, `c4-code` | The C4 skills, served whole; each file is also a resource at `skill://<name>/<file>` |

## Categories

| Category | Holds |
|---|---|
| `adrs` | ADRs `0001`–`0014` and `09-architecture-decisions`, which indexes them |
| `designs` | arc42 chapters `02-constraints`, `04-solution-strategy`, `07-deployment-view`, `08-crosscutting-concepts` |
| `structures` | `05-building-block-view`, which maps each part to its ADR or chapter, and the `pipeline`, `results` and `handler-pipeline` building blocks |
| `ai` | `agent-skill-authoring`, `copilot-instruction-file-setup` |
| `config` | `config-mcp-json`, `config-github-app-yml` |
| `tech` | `technology-graph`, `shared`, `backend`, `desktop-and-phone`, `web`, `testing`, `tooling` |

## Where to start

| Question | Call |
|---|---|
| Solution, module or test layout | `get_guide("05-building-block-view")`, then the ADR or chapter it maps the part to |
| Platform, build, packages | `get_guide("0001-platform-and-build")` |
| Aspire, configuration, secrets, IaC | `get_guide("0002-aspire-configuration-and-infrastructure")` |
| Logging, tracing, resilience | `get_guide("0004-observability-and-resilience")` |
| EF Core, migrations, transactions, read ports, the optional outbox | `get_guide("0005-persistence-and-messaging")` |
| Handlers, `Result<T>`, time | `get_guide("0006-application-layer")` |
| Decorators, validating a command, unit of work, domain event handlers | `get_guide("handler-pipeline")` |
| The `Result` cases, errors to a status | `get_guide("results")` |
| Aggregates, named rules, value objects | `get_guide("08-crosscutting-concepts")` |
| HTTP endpoints, Problem Details | `get_guide("0007-http-api")` |
| Authentication, authorization, audit | `get_guide("0008-security")` |
| Frontend | `get_guide("0009-frontend")` |
| Test stack | `get_guide("0010-testing")` |
| An MCP server in an app | `get_guide("0011-setting-up-mcp")` |
| Agents inside an app | `get_guide("0012-agents-in-applications")` |
| Instruction files, `.mcp.json` | `get_guide("0013-agent-ready-repository")` |
| Caching, flags, idempotency, code style | `get_guide("08-crosscutting-concepts")` |

## Common tags

- Architecture: `modular-monolith`, `feature-slices`, `cqrs`, `handler-pipeline`, `ddd`, `domain-model`, `building-blocks`
- API and data: `minimal-api`, `openapi`, `problem-details`, `validation`, `ef-core`, `migrations`, `unit-of-work`, `outbox`
- Platform: `aspire`, `apphost`, `service-defaults`, `configuration`, `secrets`, `deployment`
- Quality: `testing`, `playwright`, `opentelemetry`, `logging`, `resilience`, `security`, `zero-trust`
- Agents: `mcp`, `skills`, `agents-md`, `instructions`
