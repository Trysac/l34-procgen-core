# ADR-0007 — Name "Seedworks", NuGet id `Trysac.Seedworks` · `revisable-por-miguel`

- Status: accepted (revisable-por-miguel) · Date: 2026-11-20

## Context
The ficha asked to verify that "Seedworks" does not collide with existing packages
(checked 2026-11-20): the exact NuGet id `Seedworks` is free, npm `seedworks` is free, but the
`Seedworks.*` prefix is used by third-party packages (`Seedworks.Persistence`,
`Seedworks.Settings`) and "seedwork" is a common DDD term (several GitHub repos).

## Decision
Keep **Seedworks** as the product name (C# namespace `Seedworks`, C++ namespace `sw`, CMake
target `seedworks`), and publish the NuGet package as **`Trysac.Seedworks`** so that the id is
unambiguous and can be prefix-reserved for the account.

## Consequences
Alternatives if Miguel prefers: "Samesed" or "Trysac.ProcGen" (ficha §13). Renaming touches the
csproj `PackageId`, the README and the Hub manifest only.
