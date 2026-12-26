using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Draggables;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// A build pipeline whose jobs are joined by <see cref="Connector"/>s. A run is one timeline: pulses carry the work along the lines,
/// and a job starts as the last of its pulses arrives.
/// </summary>
public partial class PipelinePage : ShowcasePage
{
    private const double Travel = 600;
    private const double Recolor = 300;
    // Below this width six jobs in a row would leave no line between them to see.
    private const double WideFrom = 760;
    private const double StageHeight = 92;
    private const double LaneHeight = 130;
    private const string Scan = "Scan";
    private const string Flaky = "UI tests";

    private static readonly PipelineGraph Short = new(
        new("Checkout", 500),
        new("Build", 1100, "Checkout"),
        new("Unit tests", 900, "Build"),
        new(Flaky, 1500, "Build"),
        new("Package", 700, "Unit tests", Flaky),
        new("Deploy", 900, "Package"));

    private static readonly PipelineGraph Scanned = Short.Insert(Scan, 800, before: "Package");

    private static readonly IBrush Idle = Palette.AccentDim;

    private readonly Dictionary<string, PipelineNode> _nodes = [];
    private readonly Dictionary<string, Draggable> _drags = [];
    private PipelineGraph _graph = Short;
    private Scope _runs = null!;
    private bool _vertical;

    public PipelinePage()
    {
        InitializeComponent();
        HowCode.Code = string.Join("\n\n", Snippets.PipelineRun, Snippets.PipelineConnect, Snippets.PipelineJob);
    }

    protected override void OnAttached()
    {
        Lines.Children.Clear();
        Nodes.Children.Clear();
        _graph = Short;
        ScanButton.Content = "Add a scan";
        _runs = Presto.CreateScope();
        foreach (var job in Scanned.Jobs)
            AddJob(job);
        ResetRuns();
        Arrange();
    }

    private void AddJob(PipelineJob job)
    {
        #region snippet PipelineJob
        var node = new PipelineNode(job);
        node.AnimateLayout(450, Eases.OutQuint);
        // No throw: a job stays where it is let go.
        _drags[job.Name] = PrestoAvalonia.CreateDraggable(node, new() { Container = Board, ContainerFriction = 1, MaxVelocity = 0 });
        #endregion
        Presence.SetEnter(node, Recipes.PopIn());
        Presence.SetExit(node, Recipes.ScaleOut());
        _nodes[job.Name] = node;
    }

    private void Arrange()
    {
        foreach (var (name, node) in _nodes)
        {
            var shown = _graph.Jobs.Any(job => job.Name == name);
            if (shown && node.Parent is null)
                Nodes.Children.Add(node);
            else if (!shown)
                Nodes.Children.Remove(node);
        }
        Place();
        Connect();
    }

    private void Place()
    {
        var stages = _graph.Stages();
        var along = string.Join(',', Enumerable.Repeat(_vertical ? $"{StageHeight}" : "*", stages.Count));
        Nodes.ColumnDefinitions = new(_vertical ? "*,*" : along);
        Nodes.RowDefinitions = new(_vertical ? along : $"{LaneHeight},{LaneHeight}");
        for (var stage = 0; stage < stages.Count; stage++)
        {
            var jobs = stages[stage];
            for (var lane = 0; lane < jobs.Count; lane++)
            {
                var node = _nodes[jobs[lane].Name];
                var span = jobs.Count == 1 ? 2 : 1;
                Grid.SetColumn(node, _vertical ? lane : stage);
                Grid.SetRow(node, _vertical ? stage : lane);
                Grid.SetColumnSpan(node, _vertical ? span : 1);
                Grid.SetRowSpan(node, _vertical ? 1 : span);
            }
        }
    }

    #region snippet PipelineConnect
    // A line that still joins the same two jobs stays; the others give way to new ones that draw themselves on.
    private void Connect()
    {
        var links = _graph.Links.Select(link => (From: (Control?)_nodes[link.From], To: (Control?)_nodes[link.To])).ToList();
        Lines.Children.RemoveAll(AllLines.Where(line => !links.Contains((line.From, line.To))).ToList());
        var added = links.Where(link => !AllLines.Any(line => (line.From, line.To) == link))
            .Select(link => new Connector { From = link.From, To = link.To, Curvature = .35, Stroke = Idle, PulseColor = Palette.AccentPale.Color })
            .ToList();
        Lines.Children.AddRange(added);
        foreach (var line in AllLines)
            (line.FromSide, line.ToSide) = _vertical ? (ConnectorSide.Bottom, ConnectorSide.Top) : (ConnectorSide.Right, ConnectorSide.Left);
        Recipes.DrawIn(duration: 700, stagger: true).Animate(added);
    }
    #endregion

    private IEnumerable<Connector> AllLines => Lines.Children.Cast<Connector>();

    #region snippet PipelineRun
    // Each job's part goes on one timeline, at the times the plan gives it.
    private void Play(IReadOnlySet<string> passed, string? failing) => _runs.Execute(_ =>
    {
        var run = Presto.CreateTimeline(new() { OnComplete = _ => EndRun(failing is not null) });
        foreach (var step in _graph.Plan(passed, failing, Travel))
        {
            var node = _nodes[step.Job.Name];
            var incoming = AllLines.Where(line => line.To == node).ToList();
            node.Status = PipelineStatus.Waiting;
            // What a retried job waits for has passed already, so its work is sent again.
            if (step.Job.Needs.All(passed.Contains))
                incoming.ForEach(line => Send(run, line, 0));

            run.Call(_ => Show(PipelineStatus.Running, ConnectorFlow.Dashes), step.Start)
                .Add(node, Tint(Border.BorderBrushProperty, Palette.Amber), step.Start)
                .Add(node.Ring, b => b.Draw(from: "0 0", to: "0 1").Duration(step.Job.Work).Ease(Eases.None), step.Start)
                .Call(_ => Show(step.Passes ? PipelineStatus.Passed : PipelineStatus.Failed, ConnectorFlow.None), step.End)
                .Add(node, Tint(Border.BorderBrushProperty, step.Passes ? Palette.Aqua : Palette.Coral), step.End)
                .Add(node.Mark, Recipes.DrawIn(duration: Recolor), step.End);
            if (step.Passes)
            {
                foreach (var line in AllLines.Where(line => line.From == node))
                    Send(run, line, step.End);
            }
            else
            {
                run.Add(incoming, Tint(Connector.StrokeProperty, Palette.Coral), step.End);
            }

            void Show(PipelineStatus status, ConnectorFlow flow)
            {
                node.Status = status;
                incoming.ForEach(line => line.Flow = flow);
            }
        }
    });

    private static void Send(Timeline run, Connector line, double at) => run
        .Sync(line.Pulse(duration: Travel), at)
        .Add(line, Tint(Connector.StrokeProperty, Palette.Aqua), at);
    #endregion

    private static AnimationBuilder Tint(Avalonia.AvaloniaProperty property, IBrush brush) =>
        Presto.Build().Property(property, TweenValue.Of(brush)).Duration(Recolor);

    private void EndRun(bool failed)
    {
        RunButton.Content = failed ? "Retry" : "Run";
        RunButton.IsEnabled = ScanButton.IsEnabled = true;
    }

    private void ResetRuns()
    {
        _runs.Revert();
        foreach (var node in _nodes.Values)
            node.Status = PipelineStatus.Waiting;
        foreach (var line in AllLines)
            line.Flow = ConnectorFlow.None;
        EndRun(failed: false);
    }

    private void RunClicked(object? sender, RoutedEventArgs e)
    {
        if (_nodes.Values.Any(node => node.Status == PipelineStatus.Failed))
        {
            Play(_nodes.Where(entry => entry.Value.Status == PipelineStatus.Passed).Select(entry => entry.Key).ToHashSet(), failing: null);
        }
        else
        {
            ResetRuns();
            Play(new HashSet<string>(), FailBox.IsChecked == true ? Flaky : null);
        }
        // The lines a run lights up are the ones it started with.
        RunButton.IsEnabled = ScanButton.IsEnabled = false;
    }

    private void ScanClicked(object? sender, RoutedEventArgs e) => Scope.Execute(_ =>
    {
        ResetRuns();
        var add = _graph == Short;
        _graph = add ? Scanned : Short;
        ScanButton.Content = add ? "Remove the scan" : "Add a scan";
        _drags[Scan].Reset();
        Arrange();
        // The jobs that made room keep the way they were dragged, which can now lead off the stage.
        PrestoAvalonia.AfterArrange(Nodes, () =>
        {
            foreach (var drag in _drags.Values)
                drag.Refresh();
        });
    });

    private void StageSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        var vertical = e.NewSize.Width < WideFrom;
        if (vertical == _vertical)
            return;
        _vertical = vertical;
        foreach (var drag in _drags.Values)
            drag.Reset();
        Scope.Execute(_ => Arrange());
    }
}
