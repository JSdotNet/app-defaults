workspace "JSdotNet App Defaults" "The C4 model of the repository that serves the JSdotNet application defaults." {
    !identifiers hierarchical

    model {
        developer = person "Developer" "Starts or maintains a JSdotNet .NET application."
        maintainer = person "Maintainer" "Changes the defaults and the tools in this repository."

        agentHost = softwareSystem "Agent host" "Claude Code, GitHub Copilot, VS Code or Visual Studio, running a coding agent." "External"
        aspireCli = softwareSystem "Aspire CLI" "Scaffolds and updates apps from an Aspire config source." "External"
        github = softwareSystem "GitHub" "Hosts the repository, runs CI and serves raw files from main." "External"
        nuget = softwareSystem "NuGet.org" "Hosts the published packages." "External"

        system = softwareSystem "App Defaults" "Serves the JSdotNet application defaults to agents, the Aspire CLI and devbook projects." {
            defaults = container "Defaults" "The ADRs, arc42 chapters, technology ratings and AI setup, indexed by index.json." "Markdown" "Content"
            mcp = container "MCP server" "Serves the defaults as tools, resources, prompts and skills over stdio." "JSdotNet.AppDefaults.Mcp, .NET tool"
            shared = container "Server library" "Catalogs, tools, prompts, resources and the usage log behind the server." "JSdotNet.MCP.Shared, .NET library"
            c4 = container "C4 generator" "Writes the containers, components and code levels of a devbook C4 model from a .NET repository." "JSdotNet.Generators.C4, .NET tool"
            domain = container "Domain packages" "Results, entities and named rules, rule proofs, form validation, the handler pipeline and the unit of work for an application to reference." "JSdotNet.Results, JSdotNet.Domain, JSdotNet.Validation, JSdotNet.Handlers, JSdotNet.UnitOfWork, .NET libraries"
            aspire = container "Aspire config source" "The golden-setup template, aspire.config.json and the shared hosting integration." "Aspire 17, .NET template and library"
            plugin = container "Agent plugin" "The app-defaults skills for Claude Code and GitHub Copilot." "Plugin manifests and SKILL.md"

            mcp -> shared "Hosts"
            shared -> defaults "Reads, from a local path when JSDOTNET_DOCS_PATH is set"
            plugin -> c4 "Runs through the c4-* skills" "dnx"
        }

        developer -> agentHost "Asks for defaults-compliant code"
        developer -> aspireCli "Runs aspire new"
        maintainer -> system "Changes defaults and tools through pull requests"
        agentHost -> system.mcp "Calls list_guides, search_guides and get_guide" "MCP over stdio"
        agentHost -> system.plugin "Loads the skills"
        aspireCli -> system.aspire "Reads the template and integration" "git"
        system.shared -> github "Reads index.json and documents from main" "HTTPS"
        agentHost -> nuget "Fetches the server package" "dnx"
        github -> nuget "Publishes the packages on merge to main" "GitHub Actions"
    }

    views {
        systemContext system context "System context" {
            include *
        }

        container system containers "Containers" {
            include *
        }
    }
}
