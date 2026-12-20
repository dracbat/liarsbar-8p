namespace LiarsBar8P;

/// <summary>
/// One walkable rectangle of a bar's floor, in world metres (x and z), and the height of the floor
/// there. The walker's middle never leaves the union of a bar's rectangles (<see cref="BarWalkRun"/>).
/// </summary>
internal readonly struct BarWalkArea
{
    internal readonly float XMin, XMax, ZMin, ZMax, FloorY;

    internal BarWalkArea(float xMin, float xMax, float zMin, float zMax, float floorY)
    {
        XMin = xMin;
        XMax = xMax;
        ZMin = zMin;
        ZMax = zMax;
        FloorY = floorY;
    }

    internal bool Holds(float x, float z) => x >= XMin && x <= XMax && z >= ZMin && z <= ZMax;
}

/// <summary>
/// The four bars the walk can load, as the game's build 27511429 ships them, read from the bar
/// scenes' own files (tools/isil_out/ov/v330/build-barwalk.md has the evidence and the maps).
///
/// <b>Why every number is written down here.</b> The bars were never made to be walked: only some of
/// their walls and floors have colliders (the Underground has wall planes and a floor plane, the
/// Arcade a floor plane, Tocka none, and Fengdu's only floor collider lies 0.95 m under its visible
/// floor). So the walk brings its own floor at the height the furniture stands on, and keeps the
/// walker inside the rooms' walls by these rectangles, measured from the wall meshes' bounds less the
/// walker's 0.3 m radius. Furniture without a collider can be walked through. The previews only open
/// on the build these were measured on (<see cref="PreviewHub"/>), so they cannot drift from the files.
///
/// <b>Names.</b> Each bar goes by the name the game's own lobby shows for it, in English as the lobby
/// does in every language, and the game's arrival title card (whose font has no Cyrillic or Chinese)
/// shows the same. The seasonal roots are the bars' own switched-off decorations, found by their names
/// in the scene (some with a trailing space or the scene's own spelling, kept exactly).
/// </summary>
internal sealed class BarWalkBar
{
    /// <summary>The test driver's name for it, and the one kept as the last picked.</summary>
    internal readonly string Id;

    /// <summary>As the game's lobby shows it.</summary>
    internal readonly string Name;

    /// <summary>The scene's place in the game's build list, and its name, which must match once it has loaded.</summary>
    internal readonly int BuildIndex;
    internal readonly string Scene;

    /// <summary>Where the walk starts (feet, x and z) and the way it faces: behind one of the table's chairs, looking at the table.</summary>
    internal readonly float StartX, StartZ, StartYaw;

    internal readonly BarWalkArea[] Areas;

    /// <summary>The decorations' roots (a root's name, or root/child for one deeper), switched off in the scene as it ships.</summary>
    internal readonly string[] Christmas, Halloween;

    /// <summary>
    /// The round table's middle and radius where the bar's own table has no collider switched on
    /// (radius 0 where it has: the walker meets the game's own).
    /// </summary>
    internal readonly float TableX, TableZ, TableRadius;

    internal BarWalkBar(string id, string name, int buildIndex, string scene, float startX, float startZ, float startYaw,
                        BarWalkArea[] areas, string[] christmas, string[] halloween,
                        float tableX = 0f, float tableZ = 0f, float tableRadius = 0f)
    {
        Id = id;
        Name = name;
        BuildIndex = buildIndex;
        Scene = scene;
        StartX = startX;
        StartZ = startZ;
        StartYaw = startYaw;
        Areas = areas;
        Christmas = christmas;
        Halloween = halloween;
        TableX = tableX;
        TableZ = tableZ;
        TableRadius = tableRadius;
    }

    /// <summary>The lowest floor of the bar, for the safety floor under everything.</summary>
    internal float LowestFloor
    {
        get
        {
            float low = float.MaxValue;
            foreach (var area in Areas)
                if (area.FloorY < low) low = area.FloorY;
            return low;
        }
    }

    /// <summary>
    /// The four, in the order the game's lobby lists its maps (and the keys 1 to 4). The two scene
    /// names with the Turkish dotless i are written with its escape, so no editor or code page can
    /// turn it into a dotted one.
    /// </summary>
    internal static readonly BarWalkBar[] All =
    {
        // The Underground (scene Game). Walls: the brick and plank walls at x -7.66 and 11.71, z -3.00
        // and -14.87 (the music stage's back wall); the developers' own wall planes stand on them too.
        // The start is just in front of the music stage, whose platform has no collider.
        new("underground", "UNDERGROUND", 9, "Game", 0.36f, -10.90f, 0f,
            new[] { new BarWalkArea(-7.36f, 11.41f, -14.57f, -3.30f, 0.31f) },
            new[] { "Christmass " },
            new[] { "Hallowen" }),

        // The Arcade (scene Game_JaponBar\u0131 in the code): the main room, its back room through the wall with the
        // door, and the bar's far side. Everything stands at 0.30 (the floor mesh's relief aside).
        new("arcade", "ARCADE", 6, "Game_JaponBar\u0131", 16.26f, -33.33f, 180f,
            new[]
            {
                new BarWalkArea(9.13f, 19.73f, -41.50f, -32.02f, 0.30f),
                new BarWalkArea(12.19f, 19.78f, -32.02f, -26.01f, 0.30f),
                new BarWalkArea(12.40f, 19.73f, -45.70f, -41.50f, 0.30f),
            },
            new[] { "christmas japonise" },
            new[] { "Hallowen" }),

        // Fengdu (scene Game_CinBar\u0131 in the code): the hall between the garage wall and the stair rail, and the
        // raised VIP room the game's own waiting camera stands in (0.19 m up: a step the walker climbs).
        // Its table's own collider is switched off in the scene, so the walk stands one in for it.
        new("fengdu", "FENGDU", 7, "Game_CinBar\u0131", 0.35f, -11.74f, 0f,
            new[]
            {
                new BarWalkArea(-6.24f, 6.85f, -16.60f, -3.95f, 0.14f),
                new BarWalkArea(-2.77f, 3.87f, -3.95f, 0.51f, 0.33f),
            },
            new[] { "Christmass " },
            new[] { "Hallowen" },
            tableX: 0.355f, tableZ: -8.905f, tableRadius: 1.07f),

        // Tocka (scene RusBari): the train carriage. Its Christmas brings the snow the scene keeps
        // switched off: the snowy ground outside and three more snowfalls.
        new("tocka", "TOCKA", 8, "RusBari", -2.47f, -8.46f, 90f,
            new[] { new BarWalkArea(-6.18f, 10.31f, -11.14f, -5.86f, 0.30f) },
            new[] { "Christmass ", "Snow", "Snow_Ground (2)", "Env left/Snow_Ground", "Env left (1)/Snow_Ground" },
            new[] { "Hallowen" }),
    };

    /// <summary>The scenes the walk may be open in (<see cref="IPreview.Scenes"/>).</summary>
    internal static string[] Scenes()
    {
        var names = new string[All.Length];
        for (int i = 0; i < All.Length; i++) names[i] = All[i].Scene;
        return names;
    }

    internal static BarWalkBar ById(string id)
    {
        foreach (var bar in All)
            if (bar.Id == id) return bar;
        return null;
    }
}
