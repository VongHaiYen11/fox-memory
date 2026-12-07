/// Everything Helper (the moon) says, and the Shade / Foxy conversations in 2 Players, in one place.
/// "[gem]" in a Helper line is drawn as the gem icon. "{0}" / "{1}" in NotYet are the pieces found / needed.
public static class HelperScript
{
    // ------------------------------------------------------------------ start of each chapter
    public static string[] ChapterStart(int chapter) => chapter switch
    {
        1 => new[]
        {
            "Welcome, Foxy! Find all 4 puzzle pieces along this trail to unlock the challenge.",
            "Signs along the way hold hints. Some are free, and some cost a few [gem] gems.",
            "Reach the house at the end of the trail with all 4 pieces, and your real mission will be waiting there.",
        },
        2 => new[]
        {
            "The rose is waiting, Foxy! Find the 4 puzzle pieces hidden along this path.",
            "Reach the house at the end of the path with all 4 pieces, and your real mission will be waiting there.",
        },
        3 => new[]
        {
            "This is the last chapter, Foxy! 4 puzzle pieces are waiting in the wheat fields.",
            "Each piece brings back a memory. Listen closely: together they hold the answer to a riddle.",
            "Reach the house at the end of the field with all 4 pieces.",
        },
        _ => new string[0],
    };

    /// Added after the chapter start in 2 Players.
    public const string ShadeWarning =
        "Be careful, Foxy! Shade is out there and wants to stop your journey. Watch out for the traps!";

    // ------------------------------------------------------------------ at the house
    /// Reaching the house without all the puzzle pieces (every chapter).
    public const string NotYet = "Not yet, Foxy! You have {0}/{1} puzzle pieces. Go back and find the rest.";

    /// Chapter 1 gatekeeper: spoken once when the eagle first shoves Foxy back from the house.
    public const string Chapter1GateWarning =
        "That eagle guards the house, Foxy! You have {0}/{1} puzzle pieces, and it will only let you in with all of them. Go back and find the rest.";

    /// Chapter 1 gatekeeper: spoken when the fourth piece opens the gate.
    public const string Chapter1GateOpen =
        "Good job, Foxy! All 4 puzzle pieces are yours. The eagle will let you in now.";

    public const string Chapter1Mission =
        "You found all 4 pieces! Here is your real mission: tell me what you can see in this picture.";

    public static readonly string[] Chapter2Mission =
    {
        "You made it to the house, Foxy! Now for your real mission...",
        "Three keepsakes are hidden along the path: a rose, a watering can and an hourglass. Find them all to learn what makes the rose so special!",
    };
    public const string Chapter2KeepsakesMissing =
        "Some keepsakes are still out there, Foxy. Look carefully, they like to hide!";
    public const string Chapter2AllKeepsakes =
        "You found every keepsake! Let's see what makes the rose so special.";

    /// After the passcode in chapter 3; the ending music starts with the first line.
    public static readonly string[] Chapter3Ending =
    {
        "Congratulations, Foxy! You've finished every mission and gathered all the memories.",
        "Perhaps the journey was never about finding him, but remembering why he mattered.",
        "See, Foxy? Just like the fox in the story, this golden wheat will always remind you of the Little Prince.",
        "Even when he's not by your side, a little piece of him will always be with you.",
    };

    // ------------------------------------------------------------------ 2 Players: Shade vs Foxy
    public struct Line
    {
        public bool shade;
        public string text;
        public Line(bool shade, string text) { this.shade = shade; this.text = text; }
    }

    public static Line[] Conversation(int chapter) => chapter switch
    {
        2 => new[]
        {
            new Line(true, "Still chasing after a dream, little fox? Don't you ever get tired?"),
            new Line(false, "Some things are worth every step, Shade."),
        },
        3 => new[]
        {
            new Line(true, "This is your last chance to turn back, Foxy. There's nothing waiting for you at the end."),
            new Line(false, "Then I suppose I'll just have to see for myself."),
            new Line(true, "Heh. Don't say I didn't warn you. Let's see how far you get this time!"),
        },
        _ => new[]
        {
            new Line(true, "Your little journey ends here. You'll never reach the Little Prince!"),
            new Line(false, "You can make this difficult, but you won't make me turn back."),
        },
    };
}
