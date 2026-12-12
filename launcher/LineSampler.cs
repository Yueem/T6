using System.Diagnostics;

namespace T6Launcher;

internal static class LineSampler
{
    internal const int Rounds = 3;
    internal const int MinimumSuccessfulRounds = 2;

    internal readonly record struct Summary(int Successes, long? Median, string LastError);
    private readonly record struct Probe(long? Milliseconds, string Error);

    internal static async Task<Summary[]> RunAsync(HttpClient client,
        IReadOnlyList<string> urls, Action<int> roundStarted, CancellationToken cancellation)
    {
        var rounds = new Probe[Rounds][];
        for (int round = 0; round < Rounds; round++)
        {
            cancellation.ThrowIfCancellationRequested();
            roundStarted(round + 1);
            rounds[round] = await Task.WhenAll(urls.Select(url => MeasureAsync(client, url, cancellation)));
            if (round + 1 < Rounds)
                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellation);
        }

        var summaries = new Summary[urls.Count];
        for (int index = 0; index < summaries.Length; index++)
        {
            var samples = rounds.Select(round => round[index]).ToArray();
            var completed = samples.Where(sample => sample.Milliseconds.HasValue)
                .Select(sample => sample.Milliseconds!.Value).Order().ToArray();
            long? median = completed.Length switch
            {
                0 => null,
                2 => (completed[0] + completed[1] + 1) / 2,
                _ => completed[completed.Length / 2],
            };
            summaries[index] = new Summary(completed.Length, median, samples[^1].Error);
        }
        return summaries;
    }

    internal static int Choose(IReadOnlyList<Summary> results)
    {
        int selected = -1;
        for (int i = 0; i < results.Count; i++)
        {
            var current = results[i];
            if (current.Successes < MinimumSuccessfulRounds || current.Median is null)
                continue;
            if (selected < 0 || current.Successes > results[selected].Successes
                || (current.Successes == results[selected].Successes && current.Median < results[selected].Median))
                selected = i;
        }
        return selected;
    }

    private static async Task<Probe> MeasureAsync(HttpClient client, string url, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(4));
        var timer = Stopwatch.StartNew();
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return response.IsSuccessStatusCode
                ? new Probe(timer.ElapsedMilliseconds, "")
                : new Probe(null, $"HTTP {(int)response.StatusCode}");
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return new Probe(null, "逾時");
        }
        catch (HttpRequestException)
        {
            return new Probe(null, "連線失敗");
        }
    }
}
