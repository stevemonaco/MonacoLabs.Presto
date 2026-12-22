using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PrestoGallery.Showcase.Pages;

/// <summary>One section of the Load-in page, and the request that fills it.</summary>
public abstract partial class LoadInSection(string path) : ObservableObject
{
    private CancellationToken _token;

    public string Path => path;

    /// <summary>Whether the skeleton shows in place of the content.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; } = true;

    /// <summary>Whether the last response was an error, which stays set while a retry loads.</summary>
    [ObservableProperty]
    public partial bool HasFailed { get; private set; }

    [ObservableProperty]
    public partial string Status { get; private set; } = "pending";

    /// <summary>Requests the section; canceling <paramref name="token"/> leaves it loading.</summary>
    public async Task LoadAsync(CancellationToken token)
    {
        _token = token;
        Status = "pending";
        IsLoading = true;
        var sent = Stopwatch.GetTimestamp();
        var code = 200;
        try
        {
            await FetchAsync(token);
        }
        catch (HttpRequestException e)
        {
            code = (int)e.StatusCode!;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        Status = $"{code} · {Stopwatch.GetElapsedTime(sent).TotalMilliseconds:0} ms";
        HasFailed = code != 200;
        IsLoading = false;
    }

    [RelayCommand]
    private Task Retry() => LoadAsync(_token);

    protected abstract Task FetchAsync(CancellationToken token);
}

/// <inheritdoc cref="LoadInSection"/>
public sealed partial class LoadInSection<T>(FakeApi api, string path) : LoadInSection(path)
{
    /// <summary>The last response, which stays on screen while a reload fades it out.</summary>
    [ObservableProperty]
    public partial T? Data { get; private set; }

    protected override async Task FetchAsync(CancellationToken token) => Data = await api.GetAsync<T>(Path, token);
}
