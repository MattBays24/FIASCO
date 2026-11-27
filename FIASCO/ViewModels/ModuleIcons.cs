namespace FIASCO.ViewModels;

/// <summary>
/// The Segoe MDL2 Assets glyph for each module, used on the module cards,
/// the home page and the results page. Unknown modules get a generic one.
/// </summary>
public static class ModuleIcons
{
    public static string For(string moduleId) => moduleId switch
    {
        "duplicates" => "",    // Copy
        "installers" => "",    // Download
        "large-files" => "",   // Document
        "temp-files" => "",    // Delete
        "empty-folders" => "", // Folder
        "old-files" => "",     // Clock
        _ => ""                // All apps
    };
}
