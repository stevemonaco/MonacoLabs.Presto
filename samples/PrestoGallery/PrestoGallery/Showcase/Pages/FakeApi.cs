using System.Net;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

/// <summary>An account service with invented data, whose responses take as long as <see cref="Network"/> says.</summary>
/// <param name="delay">Waits for a response, <see cref="Task.Delay(TimeSpan, CancellationToken)"/> outside of tests.</param>
public sealed class FakeApi(Func<TimeSpan, CancellationToken, Task> delay)
{
    public static readonly IReadOnlyList<Preset> Presets =
    [
        new("Fast", 120, 180),
        new("Typical", 400, 1400),
        new("Slow 3G", 2000, 4000),
        new("Flaky", 400, 1400, FailsOnce: true),
    ];

    private static readonly TimeSpan ParseTime = TimeSpan.FromMilliseconds(400);

    private static readonly string[] Roles = ["Owner", "Billing", "Support", "Warehouse"];

    private static readonly Dictionary<string, object> Responses = new()
    {
        ["/api/profile"] = new Profile("Harbor Supply Co.", "HS", "Studio plan, 4 seats"),
        ["/api/kpis"] = new Kpi[] { new("Revenue, USD", 84210), new("Orders", 1284), new("Visitors", 23470), new("Refunds", 37) },
        ["/api/revenue"] = Datasets.Bars[0],
        ["/api/orders"] = Datasets.Cards.Take(4).ToArray(),
        ["/api/team"] = Roles.Zip(Datasets.Cards.Select(card => card.Owner).Distinct(), (role, name) => new Member(name, role)).ToArray(),
    };

    private readonly RandomGenerator _jitter = Utils.CreateSeededRandom(2029);
    private bool _failsNext;

    /// <summary>The latency of the calls that follow; setting it, also to the same preset, arms its failure.</summary>
    public Preset Network
    {
        get;
        set
        {
            field = value;
            _failsNext = value.FailsOnce;
        }
    } = Presets[1];

    /// <summary>Whether each response blocks the calling thread for 400 ms as it arrives, as deserializing it would on a slow device.</summary>
    public bool ParsesHeavily { get; set; }

    public async Task<T> GetAsync<T>(string path, CancellationToken token)
    {
        await delay(TimeSpan.FromMilliseconds(_jitter(Network.Fastest, Network.Slowest)), token);
        token.ThrowIfCancellationRequested();
        if (_failsNext && path == "/api/orders")
        {
            _failsNext = false;
            throw new HttpRequestException("The order service is down.", null, HttpStatusCode.ServiceUnavailable);
        }
        if (ParsesHeavily)
            Thread.Sleep(ParseTime);
        return (T)Responses[path];
    }

    /// <summary>A network's latency range in milliseconds, and whether one request fails the first time.</summary>
    public sealed record Preset(string Name, double Fastest, double Slowest, bool FailsOnce = false);

    public sealed record Profile(string Name, string Initials, string Plan);

    public sealed record Kpi(string Label, double Value);

    public sealed record Member(string Name, string Role);
}
