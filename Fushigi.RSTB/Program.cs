using ResourceSizeTable;
using System.IO;
using System.Reflection.Metadata;

internal class Program
{
    public const string Version = "v0.5.0";

    private static void Main(string[] args)
    {
        var rom_path = args.Length == 0 ? Environment.CurrentDirectory : args[0];
        var rel_rstb_folder = Path.Combine("System", "Resource");
        var rstb_folder = "";

        if (Directory.Exists(Path.Combine(rom_path, rel_rstb_folder)))
        {
            rstb_folder = Path.Combine(rom_path, rel_rstb_folder);
        }
        else
        {
            Console.WriteLine("Error: Could not find folder '/System/Resource'.");
            Console.Read();
            return;
        }

        foreach (var sizetable in Directory.GetFiles(rstb_folder)) {
            if (sizetable.Contains(".rsizetable.zs"))
            {
                var game_version = sizetable.Replace("\\", "/").Split("/").Last().Split('.')[^3];
                if (!File.Exists(sizetable))
                {
                    Console.WriteLine($"Error: Could not find RSTB in location {sizetable}.");
                    Console.Read();
                    return;
                }

                Console.WriteLine("RSTB found.");
                ResourceSizeTable.ResourceSizeTable rstb = new ResourceSizeTable.ResourceSizeTable(sizetable);

                rstb.UpdateTable(rom_path, game_version);

                rstb.Save(sizetable);

                Console.WriteLine($"Created RSTB for game version {game_version}.");
            }
        }

        Console.WriteLine("All sizetables created. Press enter to exit.");
        Console.Read();
    }
}