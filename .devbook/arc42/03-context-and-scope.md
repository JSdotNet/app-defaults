# 03. Context and Scope

```meta
c4: [system]
```

![System context](c4:context)

The system serves the JSdotNet application defaults three ways: an agent host calls the MCP
server or loads the agent plugin, the Aspire CLI scaffolds from the config source, and a
devbook project links the documents. GitHub holds the source and serves the documents from
`main`; NuGet.org holds the packages. What a default says, and the app a developer builds
from it, are outside this system.
