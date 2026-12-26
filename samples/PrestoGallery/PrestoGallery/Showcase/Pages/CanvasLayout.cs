using Avalonia;

namespace PrestoGallery.Showcase.Pages;

/// <summary>The Canvas page's 500 cards in 25 clusters, seeded so every run has the same ones, and where each stands on the board.</summary>
public static class CanvasLayout
{
    /// <summary>The height of a cluster's header, above its cards.</summary>
    public const double Header = 96;

    private const int ClusterColumns = 5;
    private const int CardColumns = 4;
    private const int CardRows = 5;
    private const int Columns = ClusterColumns * CardColumns;
    private const double CardGap = 24;
    private const double ClusterPadding = 32;
    private const double ClusterGap = 72;

    private static readonly Size s_card = new(240, 160);

    private static readonly Size s_cluster = new(
        (CardColumns * (s_card.Width + CardGap)) - CardGap + (2 * ClusterPadding),
        Header + (CardRows * (s_card.Height + CardGap)) - CardGap + ClusterPadding);

    // Short enough to be read on a cluster's block on a phone.
    private static readonly string[] s_names =
    [
        "Search", "Maps", "Billing", "Audio", "Charts",
        "Forms", "Mobile", "Icons", "Login", "Sync",
        "Print", "Chat", "Growth", "Video", "Tasks",
        "Photos", "Import", "Music", "Themes", "Travel",
        "Health", "Backup", "Export", "Inbox", "Motion",
    ];

    private static readonly string[] s_titles =
    [
        "Faster start", "Dark mode", "Empty state", "Undo", "Shortcuts", "Offline use", "First run", "Bulk edit", "Sharing", "Drag and drop",
        "Saved views", "Quick add", "Touch targets", "Error texts", "Loading", "Settings", "Filters", "History", "Reminders", "Templates",
    ];

    private static readonly string[] s_texts =
    [
        "Asked for in every other interview, and still a workaround.", "A small change that most people would notice on the first day.",
        "The old version stays until this one has run for a month.", "Two sketches exist; the second one tested better.",
        "Works on a desk, falls apart on a train.", "Cut the steps from five to two and measure again.",
        "Needs a decision on what happens to the old data.", "Nobody found it where it is now.",
        "Ship it behind a switch and ask ten teams.", "The first half is done, the hard half is not.",
    ];

    private static readonly string[] s_owners = ["A. Mori", "B. Okafor", "C. Lindqvist", "D. Navarro", "E. Sato", "F. Kaur"];

    public static readonly IReadOnlyList<CanvasCluster> Clusters = [.. s_names.Select((name, i) =>
    {
        var (row, column) = Math.DivRem(i, ClusterColumns);
        var at = new Point(ClusterGap + (column * (s_cluster.Width + ClusterGap)), ClusterGap + (row * (s_cluster.Height + ClusterGap)));
        return new CanvasCluster(name, Palette.Categorical[(column + (row * 3)) % Palette.Categorical.Count], new Rect(at, s_cluster));
    })];

    /// <summary>Row after row across the whole board.</summary>
    public static readonly IReadOnlyList<CanvasCard> Cards = Deal();

    public static readonly Size Board = new(Clusters[^1].Bounds.Right + ClusterGap, Clusters[^1].Bounds.Bottom + ClusterGap);

    /// <summary>The five stops of the tour: a cluster and a card, far from each other, twice, and then everything.</summary>
    public static readonly IReadOnlyList<Rect> Tour = [Clusters[6].Bounds, Cards[118].Bounds, Clusters[15].Bounds, Cards[493].Bounds, new Rect(Board)];

    /// <summary>The card <paramref name="across"/> columns and <paramref name="down"/> rows from <paramref name="card"/>, in the next cluster too, or null past the board's edge.</summary>
    public static CanvasCard? Neighbor(CanvasCard card, int across, int down)
    {
        var (column, row) = (card.Column + across, card.Row + down);
        return column is >= 0 and < Columns && row >= 0 && row < Cards.Count / Columns ? Cards[(row * Columns) + column] : null;
    }

    public static CanvasCard? CardAt(Point at) => Cards.FirstOrDefault(card => card.Bounds.Contains(at));

    public static CanvasCluster? ClusterAt(Point at) => Clusters.FirstOrDefault(cluster => cluster.Bounds.Contains(at));

    private static CanvasCard[] Deal()
    {
        var random = new Random(500);
        var titles = Clusters.Select(_ =>
        {
            string[] shuffled = [.. s_titles];
            random.Shuffle(shuffled);
            return shuffled;
        }).ToArray();
        return [.. Enumerable.Range(0, Clusters.Count * CardColumns * CardRows).Select(i =>
        {
            var (row, column) = Math.DivRem(i, Columns);
            var cluster = (row / CardRows * ClusterColumns) + (column / CardColumns);
            var (x, y) = (column % CardColumns, row % CardRows);
            var at = Clusters[cluster].Bounds.Position
                + new Point(ClusterPadding + (x * (s_card.Width + CardGap)), Header + (y * (s_card.Height + CardGap)));
            return new CanvasCard(column, row, Clusters[cluster], new Rect(at, s_card), titles[cluster][(y * CardColumns) + x],
                s_texts[random.Next(s_texts.Length)], s_owners[random.Next(s_owners.Length)], random.Next(1, 90));
        })];
    }
}
