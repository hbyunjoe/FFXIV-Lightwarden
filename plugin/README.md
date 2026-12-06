# Lightwarden's Dalamud plugin: source

The source of Lightwarden's Dalamud plugin, version 1.207.1, as its public release is built. The plugin does most of its work
through Lightwarden's ReShade add-on and effects, which aren't part of this source or of this licence (see LICENSE.md one
folder up).

## Licence

Copyright (C) 2026 hbyunjoe

This program is free software: you can redistribute it and/or modify it under the terms of the GNU Affero General Public
License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version.

This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU Affero General Public License for more details: its full text
is in [LICENSE](LICENSE).

## Building

1. Install the .NET 10 SDK.
2. Start the game once through XIVLauncher with Dalamud enabled, so Dalamud's files are in `%AppData%\XIVLauncher\addon\Hooks\dev`.
3. In this folder:

   ```
   dotnet build -c Release "-p:DalamudLibPath=%AppData%\XIVLauncher\addon\Hooks\dev" --configfile NuGet.Config
   ```

The plugin is then in `bin\Release\net10.0-windows` (`Lightwarden.dll`, `Lightwarden.json` and `Lightwarden.deps.json`).
