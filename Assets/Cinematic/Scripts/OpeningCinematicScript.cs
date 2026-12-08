/// Everything the opening cinematic says, in one place: the narration subtitles (with the seconds they show,
/// counted from the start of the cinematic, which is also the start of the song) and the title card.
public static class OpeningCinematicScript
{
    public readonly struct Cue
    {
        public readonly float start, end;
        public readonly string text;
        public Cue(float start, float end, string text) { this.start = start; this.end = end; this.text = text; }
    }

    public static readonly Cue[] Narration =
    {
        // Scene 1 - A Forgotten World
        new Cue(1.5f, 7.0f, "Once upon a time, there was a world filled with beautiful memories..."),
        // Scene 2 - The Lost Memories
        new Cue(9.0f, 16.5f, "But as time passed, those precious memories began to disappear..."),
        // Scene 3 - The Little Fox
        new Cue(19.0f, 23.0f, "Among the forgotten memories, a little fox began a journey..."),
        new Cue(23.5f, 27.5f, "To find the fragments of a story that was once so dear."),
        // Scene 4 - A Journey Begins
        new Cue(29.5f, 33.0f, "Each fragment holds a story."),
        new Cue(33.5f, 37.5f, "Each story holds something worth remembering."),
        // Scene 5 - The Beginning
        new Cue(38.5f, 42.0f, "Some things may fade with time..."),
        new Cue(42.5f, 46.5f, "But the memories we treasure never truly disappear."),
    };

    /// Captions over the three memory cards in Scene 4.
    public const string DrawingCaption = "The Drawing";
    public const string RoseCaption = "The Rose";
    public const string WheatCaption = "Golden Wheat";

    public const string Title = "The Fox Memory";
    public const string Tagline = "Every memory tells a story.";
    public const string Continue = "Press any key to continue";
}
