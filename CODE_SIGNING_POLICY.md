# Code signing policy

Windows builds of NF-RIPPERDOC (GameDoctor) are meant to be signed.

> Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).
> *(This line applies once the project has been accepted by SignPath Foundation. Until then, releases are unsigned.)*

## What is signed

Only release builds that GitHub Actions produces from the public source code in this repository
(workflow [`.github/workflows/release.yml`](.github/workflows/release.yml)). Builds made on a personal computer are never signed.
The signed files are the project's own `GameDoctor.exe`, `GameDoctor.dll` and `GameDoctor.Core.dll`. Third-party files shipped with the
.NET runtime keep their original Microsoft signatures.

## Team roles

| Role | Members |
|---|---|
| Authors / committers | [Noisefloor (@johnwho2410)](https://github.com/johnwho2410) |
| Reviewers | [Noisefloor (@johnwho2410)](https://github.com/johnwho2410) |
| Approvers (approve each signing request) | [Noisefloor (@johnwho2410)](https://github.com/johnwho2410) |

All members use multi-factor authentication for GitHub and SignPath. Every signing request is approved by hand.

## Privacy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

In detail, NF-RIPPERDOC only connects to the internet when you ask it to:

- downloading Intel PresentMon for frame-time recording (after confirmation, verified by SHA-256),
- downloading the optional community function names (cp2077-symbols, after confirmation, verified by SHA-256),
- the optional AI analysis, using a provider and account you configure yourself, only when you click the button.

There is no telemetry and no account. Settings and recordings stay in `%LOCALAPPDATA%\GameDoctor` on your PC.

## Third-party components

All components are open source: .NET (MIT), Anthropic C# SDK (Apache-2.0), Microsoft.Extensions.AI.Abstractions (MIT),
System.Diagnostics.EventLog and System.Security.Cryptography.ProtectedData (MIT). PresentMon (MIT) and cp2077-symbols (MIT)
are not shipped; they are downloaded on request.
