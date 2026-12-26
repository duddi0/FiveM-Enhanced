# Shared Cross-Resource C# Libraries

Place any `.csproj` class libraries that should be shared across multiple resources under `src/resources/` here, and reference them via `<ProjectReference>` from each resource's `.Server`, `.Client`, or `.Shared` project.
