using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PrestoGallery.Showcase.Pages;

/// <summary>An account overview whose five sections each wait on a request of their own, all sent together.</summary>
public sealed partial class LoadInViewModel : ObservableObject
{
    private CancellationTokenSource _cancel = new();

    public LoadInViewModel() : this(new FakeApi(Task.Delay))
    {
    }

    public LoadInViewModel(FakeApi api)
    {
        Api = api;
        Profile = new(api, "/api/profile");
        Kpis = new(api, "/api/kpis");
        Revenue = new(api, "/api/revenue");
        Orders = new(api, "/api/orders");
        Team = new(api, "/api/team");
        Sections = [Profile, Kpis, Revenue, Orders, Team];
    }

    /// <summary>The heights of the bones that stand in for the revenue chart's bars.</summary>
    public static IReadOnlyList<double> ChartBones { get; } = Datasets.Bars[1];

    public static IEnumerable<int> FourBones { get; } = Enumerable.Range(0, 4);

    public static IEnumerable<int> SixBones { get; } = Enumerable.Range(0, 6);

    public FakeApi Api { get; }

    public LoadInSection<FakeApi.Profile> Profile { get; }

    public LoadInSection<IReadOnlyList<FakeApi.Kpi>> Kpis { get; }

    public LoadInSection<IReadOnlyList<double>> Revenue { get; }

    public LoadInSection<IReadOnlyList<Datasets.Card>> Orders { get; }

    public LoadInSection<IReadOnlyList<FakeApi.Member>> Team { get; }

    /// <summary>Every section, in the order they are requested.</summary>
    public IReadOnlyList<LoadInSection> Sections { get; }

    [ObservableProperty]
    public partial FakeApi.Preset Network { get; set; } = FakeApi.Presets[1];

    partial void OnNetworkChanged(FakeApi.Preset value) => Reload();

    /// <summary>Requests every section again, dropping the requests still pending.</summary>
    [RelayCommand]
    public void Reload()
    {
        Cancel();
        _cancel = new();
        Api.Network = Network;
        foreach (var section in Sections)
            _ = section.LoadAsync(_cancel.Token);
    }

    public void Cancel() => _cancel.Cancel();
}
