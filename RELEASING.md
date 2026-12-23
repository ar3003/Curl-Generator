# Release checklist

1. Create the public GitHub repository ar3003/Curl-Generator without generated files. Push the reviewed main branch and check the Build workflow.
2. Create a GitHub Actions environment named nuget under Settings → Environments. Restrict deployments to release tags (v*) and configure approval if available.
3. In the ar3003 account on nuget.org, open Trusted Publishing and add a GitHub policy. Set owner to ar3003, repository to Curl-Generator, workflow file to publish-nuget.yml and environment to nuget. Allow new packages and versions for HttpRequestMessage.ToCurl. No long-lived API key is required.
4. Review the package ID, license and version in src/cUrlGenerator.csproj. Check the README and date the changelog. Run ./build.ps1 and inspect the .nupkg before publishing. The ID is only secured after NuGet accepts the first publication.
5. Publish a GitHub Release from the reviewed commit with a stable tag matching the project version, initially v1.0.0. This triggers publication to nuget.org. Drafts and prereleases do not publish. Ordinary pushes only build and test.
6. Verify the workflow and package listing, then install from nuget.org in a clean project. Increment the project version for every future release.

[NuGet Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)
