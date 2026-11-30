using UnityEngine;

internal static class DrawingAnswerIcons
{
    private static readonly string[][] Art =
    {
        new[]
        {
            "................", "..........####..", ".........#GG#G#.", ".........#GGGG#.",
            ".........#GG###.", ".........#GG#...", "...####...#G#...", "..#GGGG#..#G#...",
            ".#G####G##GG#...", ".#G#..#GGGG#....", ".#G#..#####.....", ".#GG###.........",
            "..#GGGG######...", "...#########....", "................", "................"
        },
        new[]
        {
            "................", "................", "....######......", "..##BBBBBB###...",
            ".#BBBBBBBBBBB#..", ".#BBBBBE#BBB###.", ".#BBBBBEEBB#B#..", ".#BBBBBE#BB#B#..",
            "..#BBBBBBBB#B#..", "..#BBBBBBB##B#..", "..#BB###BB##B#..", "..#BB#.#BB##BB#.",
            "..####.####.###.", "................", "................", "................"
        },
        new[]
        {
            "................", "................", "................", "......#####.....",
            ".....#HHHHH#....", ".....#HHHHH#....", "....#HHHHHHH#...", "....#OOOOOOO#...",
            "....#########...", "..##HHHHHHHHH##.", ".#HHHHHHHHHHHH#.", "..############..",
            "................", "................", "................", "................"
        },
        new[]
        {
            "................", "................", "......#####.....", "....##LLLLL##...",
            "..##LLLLLLLOO#..", ".#LLLLLLLOOOOL#.", ".##LLLLOOOOLL##.", ".#OO##OOOL##HH#.",
            ".#OOOO##L#HHHH#.", ".#OOOOOO#HHHHH#.", ".#OOOOOO#HHHHH#.", ".#OOOOOO#HHH##..",
            "..##OOOO#H##....", "....##OO##......", "......##........", "................"
        },
        new[]
        {
            "................", "................", "....#######.....", "..##WWWWWWW###..",
            ".#WWWWWWWWW#BW#.", ".#WWWWWWWWW#B##.", "#WWWWWWWWW#B#B#.", "#WWWWWWWWW#BBB#.",
            ".#WWWWWWWWW###..", ".#WWWWWWWW#.....", "..########......", "...#B#.#B#......",
            "...###.###......", "................", "................", "................"
        }
    };

    internal static Texture2D[] Create()
    {
        var icons = new Texture2D[Art.Length];
        for (int index = 0; index < Art.Length; index++)
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            for (int column = 0; column < size; column++)
                pixels[(size - 1 - row) * size + column] = ColorFor(Art[index][row][column]);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            icons[index] = texture;
        }
        return icons;
    }

    private static Color32 ColorFor(char glyph) => glyph switch
    {
        '#' => new Color32(63, 40, 43, 255),
        'G' => new Color32(125, 164, 69, 255),
        'B' => new Color32(113, 132, 155, 255),
        'E' => new Color32(198, 147, 151, 255),
        'H' => new Color32(152, 89, 54, 255),
        'O' => new Color32(211, 147, 79, 255),
        'L' => new Color32(239, 185, 112, 255),
        'W' => new Color32(255, 250, 227, 255),
        _ => new Color32(0, 0, 0, 0)
    };
}
