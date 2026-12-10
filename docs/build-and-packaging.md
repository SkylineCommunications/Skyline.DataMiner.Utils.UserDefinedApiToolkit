# Build and packaging

## OpenAPI generation

The NuGet package includes an MSBuild task that can generate an OpenAPI 3.0 document after the
consumer project builds. Add these properties to the consuming `.csproj`:

```xml
<PropertyGroup>
	<GenerateOpenApi>True</GenerateOpenApi>
	<OpenApiFormat>json</OpenApiFormat>
	<OpenApiInfoTitle>Items API</OpenApiInfoTitle>
	<OpenApiInfoVersion>1.0.0</OpenApiInfoVersion>
	<OpenApiInfoDescription>This is a **global description** of the API.</OpenApiInfoDescription>
	<GenerateDocumentationFile>true</GenerateDocumentationFile>
</PropertyGroup>
```

Configuration properties:

| Property | Values/default | Description |
| --- | --- | --- |
| `GenerateOpenApi` | `True` to enable | Runs the generator after the build. |
| `OpenApiFormat` | `json` | Output format; `json` or `yaml`. |
| `OpenApiInfoTitle` | Project name | API title in the generated document. |
| `OpenApiInfoVersion` | `$(Version)` | API version in the generated document. |
| `OpenApiInfoDescription` | Empty | Optional global API description in the generated document. Markdown is preserved. |
| `GenerateDocumentationFile` | Project setting | When enabled, XML comments enrich the generated document. |

The generated file is written to the build output directory as `openapi.yaml` or `openapi.json`.
When `OpenApiInfoDescription` is configured, the document contains the value in its top-level
`info` object:

```json
{
	"info": {
		"title": "Items API",
		"version": "1.0.0",
		"description": "This is a **global description** of the API."
	}
}
```

`[Consumes]`, `[Produces]`, and `[ProducesResponseType]` describe request and response metadata in
OpenAPI; they do not change runtime serialization or request handling.

Use the optional description overloads of `[ProducesResponseType]` to document the meaning of an
explicit response for a specific endpoint:

```csharp
[ProducesResponseType(404, "The requested user was not found")]
[ProducesResponseType(typeof(ErrorDto), 400, "The request contains invalid data")]
```

Existing response declarations without a description remain supported and produce an empty
description. If the same status code is declared more than once, the last declaration is used.

## Centralized installer packaging

The installer package generates the JSON metadata files used to install User-Defined APIs. Add the
installer package to a central DataMiner package project
(`<DataMinerType>Package</DataMinerType>`) and list the UDAPI projects that should be built and
included:

```xml
<PropertyGroup>
	<DataMinerType>Package</DataMinerType>
</PropertyGroup>

<ItemGroup>
	<UdapiProject Include="..\Orders API\Orders API.csproj" />
	<UdapiProject Include="..\Users API\Users API.csproj" />
</ItemGroup>
```

The installer runs a separate `dotnet build` for each listed project so restore and compilation
work from a clean checkout without `ProjectReference` entries. It then generates a metadata file
named after each project (for example, `OrdersApi.udapi.json`) and copies the files to the package
project's `SetupContent\UDAPI` directory before package creation.

`UdapiProject` uses standard MSBuild item syntax, so projects can also be selected with wildcards:

```xml
<ItemGroup>
	<UdapiProject Include="..\Apis\**\*.csproj"
				 Exclude="..\Apis\UdapiInstaller\**\*" />
</ItemGroup>
```

All matched projects must be UDAPI projects. Exclude the central package project if it is within
the wildcard scope. The installer checks for matching script XML files before building and verifies
the toolkit imports afterward. Child builds use the package build's configuration and platform;
configure package feeds through NuGet configuration so the child restores can use them.

### Installer script

Besides listing the `UdapiProject` items, the package's install script must call
`installer.InstallUserDefinedApiDefinitions(engine);` so the
generated definitions are installed. Full example:

```csharp
using System;

using Skyline.AppInstaller;
using Skyline.DataMiner.Automation;
using Skyline.DataMiner.Net.AppPackages;

using Skyline.DataMiner.Utils.UserDefinedApiToolkit.Installer;

/// <summary>
/// DataMiner Script Class.
/// </summary>
internal class Script
{
	/// <summary>
	/// The script entry point.
	/// </summary>
	/// <param name="engine">Provides access to the Automation engine.</param>
	/// <param name="context">Provides access to the installation context.</param>
	[AutomationEntryPoint(AutomationEntryPointType.Types.InstallAppPackage)]
	public void Install(IEngine engine, AppInstallContext context)
	{
		try
		{
			engine.Timeout = new TimeSpan(0, 10, 0);
			engine.GenerateInformation("Starting installation");
			var installer = new AppInstaller(Engine.SLNetRaw, context);
			installer.InstallDefaultContent();
			installer.InstallUserDefinedApiDefinitions(engine);
		}
		catch (Exception e)
		{
			engine.ExitFail($"Exception encountered during installation: {e}");
		}
	}
}
```

For the runtime API guides, see [controllers and routing](controllers-and-routing.md) and
[configuration and responses](configuration-and-responses.md).
