# Contributing

Use Windows with the .NET 10 SDK, PowerShell 7 and .NET Framework 4.8 or later.
Run `./build.ps1` from the repository root to build, test and package the library.
Run `dotnet run --project samples/Example.csproj` to print a sample command offline.

Add a regression case in tests/Program.cs for changes to command generation.
Use synthetic examples. Remove all real credentials and customer data from issues and pull requests.
Keep the library free of runtime package dependencies. Edit src/CurlGenerator.cs to update the source snippet.
Generated packages belong in artifacts/ and are excluded from Git.
