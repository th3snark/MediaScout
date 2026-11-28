using System.Runtime.InteropServices;
using System.Windows;

// ComVisible, Guid, and WPF's ThemeInfo have no MSBuild-property equivalent, so they stay as raw
// attributes here. Everything else that used to live in this file (AssemblyTitle, Description,
// UserSecretsIdAttribute, SupportedOSPlatform, NeutralResourcesLanguage) is now driven by
// MediaScout.csproj/Directory.Build.props instead, now that GenerateAssemblyInfo is no longer
// forced off - see MediaScout.csproj.
[assembly: ComVisible(false)]
[assembly: Guid("74701137-3af4-4d54-b6e7-ffda5f5d8dd5")]

[assembly: ThemeInfo(
    //Where theme specific resource dictionaries are located (used if a resource is not found in the page, or application resource dictionaries)
    ResourceDictionaryLocation.None,
    //Where the generic resource dictionary is located (used if a resource is not found in the page, app, or any theme specific resource dictionaries)
    ResourceDictionaryLocation.SourceAssembly
)]
