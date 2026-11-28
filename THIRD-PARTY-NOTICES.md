# Third-Party Notices

MediaScout is built on the open-source components and online services listed here. Each is used under its own licence, reproduced or referenced below. MediaScout's own licence is on the [License page](https://mediascout.e2e4.co.uk/license/).

This list covers what ships inside the MediaScout application (version 3.2.0.0). Tools used only to build the app, run its tests or build the website are not part of what you install and are not listed.

## Metadata services

MediaScout looks up information and artwork from these services. It is not endorsed or certified by any of them.

- **TMDB**: This product uses TMDB and the TMDB APIs but is not endorsed, certified, or otherwise approved by TMDB. [themoviedb.org](https://www.themoviedb.org/)
- **TheTVDB**: Metadata provided by TheTVDB. Please consider adding missing information or subscribing. [thetvdb.com](https://www.thetvdb.com/)
- **OpenSubtitles**: Subtitles provided by [OpenSubtitles.com](https://opensubtitles.com). [opensubtitles.com](https://www.opensubtitles.com/)

## Media players

Kodi, Plex, Emby, Jellyfin, My Movies, Media Browser and XBMC are named only to say which players can read the files MediaScout writes. MediaScout is not affiliated with, endorsed by or sponsored by any of them, and their names belong to their owners.

## The original TV Scout / MediaScout project

MediaScout began as TV Scout, an open-source project on CodePlex (tvscout.codeplex.com). Its code has since been rewritten file by file. Thanks to everyone who built it; the people involved are listed in [ORIGINS.md](ORIGINS.md).

## Icons

Two small vector glyphs in the app (the search magnifier and the "no image" picture) are from Google's [Material Design icons](https://github.com/google/material-design-icons), licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).

## FFmpeg

MediaScout reads video details and makes still images with FFmpeg. FFmpeg is not included in the installer; on first use MediaScout downloads an unmodified, LGPL-licensed Windows build of `ffmpeg` and `ffprobe` from the [BtbN FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds) project and runs them as separate programs.

FFmpeg is licensed under the GNU Lesser General Public License, version 2.1 or later. The licence text is at <https://www.gnu.org/licenses/old-licenses/lgpl-2.1.html> and the FFmpeg source code is available from <https://ffmpeg.org/download.html>.

## Microsoft .NET and Windows Presentation Foundation

MediaScout ships with the .NET runtime and WPF.

Copyright (c) .NET Foundation and Contributors. Licensed under the MIT licence (text below). Source: <https://github.com/dotnet/runtime>, <https://github.com/dotnet/wpf>.

## NuGet packages

### MIT licence

| Package | Version | Copyright |
|---|---|---|
| CommunityToolkit.Mvvm | 8.4.2 | (c) .NET Foundation and Contributors |
| FFMpegCore | 6.0.0 | Malte Rosenbjerg, Vlad Jerca, Max Bagryantsev and contributors |
| Instances | 3.1.0 | Rosenbjerg Softworks |
| Microsoft.Extensions.AmbientMetadata.Application | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Compliance.Abstractions | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Compliance.Redaction | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Configuration | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Configuration.Binder | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Configuration.CommandLine | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Configuration.EnvironmentVariables | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Configuration.FileExtensions | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Configuration.Json | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Configuration.UserSecrets | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.DependencyInjection | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.DependencyInjection.AutoActivation | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Diagnostics | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Diagnostics.ExceptionSummarization | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.FileProviders.Physical | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.FileSystemGlobbing | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Hosting | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Http | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Http.Diagnostics | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Http.Resilience | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Logging | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Logging.Configuration | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Logging.Console | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Logging.Debug | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Logging.EventLog | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Logging.EventSource | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.ObjectPool | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Options.ConfigurationExtensions | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Resilience | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Telemetry | 11.0.0 | (c) Microsoft Corporation |
| Microsoft.Extensions.Telemetry.Abstractions | 11.0.0 | (c) Microsoft Corporation |
| System.Threading.RateLimiting | 8.0.0 | (c) Microsoft Corporation |
| Velopack | 1.2.161 | Copyright (c) Velopack Ltd |
| WPF-UI | 4.3.0 | Copyright (C) 2021-2026 Leszek Pomianowski and WPF UI Contributors |
| WPF-UI.Abstractions | 4.3.0 | Copyright (C) 2021-2026 Leszek Pomianowski and WPF UI Contributors |

```
The MIT License (MIT)

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### BSD 3-Clause licence

Polly.Core, Polly.Extensions and Polly.RateLimiting 8.4.2. Copyright (c) 2024, App vNext. All rights reserved.

```
Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

3. Neither the name of the copyright holder nor the names of its contributors
   may be used to endorse or promote products derived from this software
   without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

### Microsoft Public License (Ms-PL)

Dirkster.AvalonDock and Dirkster.AvalonDock.Core 5.0.1. Copyright the AvalonDock authors and contributors, <https://github.com/Dirkster99/AvalonDock>. Used unmodified.

```
Microsoft Public License (Ms-PL)

This license governs use of the accompanying software. If you use the software,
you accept this license. If you do not accept the license, do not use the
software.

1. Definitions

The terms "reproduce," "reproduction," "derivative works," and "distribution"
have the same meaning here as under U.S. copyright law.

A "contribution" is the original software, or any additions or changes to the
software.

A "contributor" is any person that distributes its contribution under this
license.

"Licensed patents" are a contributor's patent claims that read directly on its
contribution.

2. Grant of Rights

(A) Copyright Grant- Subject to the terms of this license, including the
license conditions and limitations in section 3, each contributor grants you a
non-exclusive, worldwide, royalty-free copyright license to reproduce its
contribution, prepare derivative works of its contribution, and distribute its
contribution or any derivative works that you create.

(B) Patent Grant- Subject to the terms of this license, including the license
conditions and limitations in section 3, each contributor grants you a
non-exclusive, worldwide, royalty-free license under its licensed patents to
make, have made, use, sell, offer for sale, import, and/or otherwise dispose of
its contribution in the software or derivative works of the contribution in the
software.

3. Conditions and Limitations

(A) No Trademark License- This license does not grant you rights to use any
contributors' name, logo, or trademarks.

(B) If you bring a patent claim against any contributor over patents that you
claim are infringed by the software, your patent license from such contributor
to the software ends automatically.

(C) If you distribute any portion of the software, you must retain all
copyright, patent, trademark, and attribution notices that are present in the
software.

(D) If you distribute any portion of the software in source code form, you may
do so only under this license by including a complete copy of this license with
your distribution. If you distribute any portion of the software in compiled or
object code form, you may only do so under a license that complies with this
license.

(E) The software is licensed "as-is." You bear the risk of using it. The
contributors give no express warranties, guarantees or conditions. You may have
additional consumer rights under your local laws which this license cannot
change. To the extent permitted under your local laws, the contributors exclude
the implied warranties of merchantability, fitness for a particular purpose and
non-infringement.
```
