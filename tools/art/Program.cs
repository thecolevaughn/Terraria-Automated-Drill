// Draws every sprite in the mod, so the art needs no art program:
//
//     dotnet run --project tools\art              (from the repository root)
//     dotnet run --project tools\art -- C:\path\to\repo
//
// One art pixel is written as 2x2 pixels, which matches Terraria's chunky look.
var root = args.Length > 0 ? args[0] : FindRoot();
Console.WriteLine("writing sprites to " + root);
ModArt.Export(root);

static string FindRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (Directory.Exists(Path.Combine(dir.FullName, "AutomatedDrill"))) return dir.FullName;
    throw new InvalidOperationException("Run this from inside the repository, or pass its folder.");
}