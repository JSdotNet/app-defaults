# jsdotnet-app-defaults reference

How to reach the catalog the `jsdotnet-app-defaults` skill works over. The server holds the live
list of ids and tags: `list_guides_by_type` for one category, `list_guides` for all of it.

## Tools

| Tool | Returns |
|---|---|
| `list_guides` | Every document: id, title, description, category, path, tags |
| `list_guides_by_type(category)` | The documents of one category |
| `search_guides(query)` | Documents whose title or description holds the query as one phrase |
| `search_guides_by_tag(tag)` | Documents carrying the tag |
| `get_guide(id)` | One document's full markdown |
| `get_usage_logs(count, days)` | The latest tool calls every session on this machine recorded |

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
| `adrs` | The decisions, and `09-architecture-decisions`, which indexes them |
| `designs` | arc42 chapters on constraints, strategy, deployment and crosscutting concepts |
| `structures` | `05-building-block-view` and a page per building block |
| `ai` | Instruction-file setup and skill authoring |
| `config` | Standard configuration files |
| `tech` | Technology ratings per layer |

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
| A local database on a desktop or phone | `get_guide("0005b-local-first-persistence")` (proposed) |
| Domain and integration events, the optional outbox, change notices to screens | `get_guide("0008-messaging")` |
| Handlers, `Result<T>`, time | `get_guide("0007-application-layer")` |
| Decorators, validating a command, command and query rules | `get_guide("handler-pipeline")` |
| Unit of work, domain event handlers, the outbox and `[Durable]` | `get_guide("unit-of-work-and-outbox")` |
| The `Result` cases, errors to a status | `get_guide("results")` |
| Aggregates, named rules, value objects | `get_guide("0006-domain-layer")` (an immutable trial: `0006a-immutable-domain-layer`), `get_guide("domain-rules")`, then the domain model in `08-crosscutting-concepts` |
| HTTP endpoints, Problem Details | `get_guide("0009-http-api")` |
| Authentication, authorization, audit | `get_guide("0011-security")` |
| Frontend | `get_guide("0010-frontend")` |
| CI/CD workflows | `get_guide("ci-cd-pipeline")` |
| The shared Aspire hosting integration | `get_guide("aspire-hosting")` |
| Test stack | `get_guide("0014-testing")` |
| An MCP server in an app | `get_guide("0016-setting-up-mcp")` (inside a desktop app, proposed: `0016a-mcp-server-in-a-local-first-app`) |
| Agents inside an app | `get_guide("0017-agents-in-applications")` |
| Instruction files, `.mcp.json` | `get_guide("copilot-instruction-file-setup")` |
| Caching, flags, idempotency, code style | `get_guide("08-crosscutting-concepts")` |
