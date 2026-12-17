using System.Diagnostics;

namespace T6Launcher;

internal static class LineSampler
{
    internal const int Rounds = 3;
    internal const int MinimumSuccessfulRounds = 2;

    internal readonly record struct Summary(int Successes, long? Median, string LastError, bool StoppedEarly = false);
    private readonly record struct Probe(long? Milliseconds, string Error);

    private sealed class Sample
    {
        internal long Started;
        internal Probe? Result;
    }

    internal static async Task<Summary[]> RunAsync(HttpClient client,
        IReadOnlyList<string> urls, Action<int> roundStarted, CancellationToken cancellation)
    {
        var samples = urls.Select(_ => Enumerable.Range(0, Rounds).Select(_ => new Sample()).ToArray()).ToArray();
        var stops = urls.Select(_ => CancellationTokenSource.CreateLinkedTokenSource(cancellation)).ToArray();
        var skipped = new bool[urls.Count];

        async Task RunRoundAsync(int round)
        {
            if (round > 0)
                await Task.Delay(TimeSpan.FromMilliseconds(250 * round), cancellation);
            cancellation.ThrowIfCancellationRequested();
            roundStarted(round + 1);
            await Task.WhenAll(urls.Select((url, i) => MeasureAsync(client, url, samples[i][round], stops[i].Token)));
        }

        var all = Task.WhenAll(Enumerable.Range(0, Rounds).Select(RunRoundAsync));
        try
        {
            while (!all.IsCompleted)
            {
                await Task.WhenAny(all, Task.Delay(40, cancellation));
                cancellation.ThrowIfCancellationRequested();

                int best = -1;
                long median = long.MaxValue;
                for (int i = 0; i < samples.Length; i++)
                {
                    if (skipped[i])
                        continue;
                    var complete = Snapshot(samples[i]);
                    if (complete.Length != Rounds || complete.Any(probe => probe.Milliseconds is null))
                        continue;
                    long measured = Median(complete.Select(probe => probe.Milliseconds!.Value).ToArray());
                    if (best < 0 || measured < median)
                    {
                        best = i;
                        median = measured;
                    }
                }

                if (best < 0)
                    continue;

                // A completed 3/3 line beats a line with a failed sample. A pending sample
                // cannot finish faster than the time it has already spent waiting.
                for (int i = 0; i < samples.Length; i++)
                {
                    if (i == best || skipped[i] || !CanStop(samples[i], median, i < best))
                        continue;
                    skipped[i] = true;
                    stops[i].Cancel();
                }
            }

            await all;
            return samples.Select((line, i) =>
            {
                var probes = Snapshot(line);
                var good = probes.Where(probe => probe.Milliseconds.HasValue).Select(probe => probe.Milliseconds!.Value).ToArray();
                return new Summary(good.Length, good.Length > 0 ? Median(good) : null,
                    probes.LastOrDefault().Error ?? "", skipped[i]);
            }).ToArray();
        }
        finally
        {
            foreach (var stop in stops)
                stop.Cancel();
            try { await all; }
            catch (OperationCanceledException) { }
            finally
            {
                foreach (var stop in stops)
                    stop.Dispose();
            }
        }
    }

    private static Probe[] Snapshot(Sample[] samples)
    {
        var results = new List<Probe>(Rounds);
        foreach (var sample in samples)
            lock (sample)
                if (sample.Result is Probe probe)
                    results.Add(probe);
        return results.ToArray();
    }

    private static bool CanStop(Sample[] samples, long bestMedian, bool winsTie)
    {
        var lowerBounds = new long[Rounds];
        bool pending = false;
        bool failed = false;
        for (int i = 0; i < samples.Length; i++)
        {
            var sample = samples[i];
            lock (sample)
            {
                if (sample.Result is Probe done)
                {
                    failed |= done.Milliseconds is null;
                    lowerBounds[i] = done.Milliseconds ?? 0;
                }
                else
                {
                    pending = true;
                    lowerBounds[i] = sample.Started == 0 ? 0 : (long)Stopwatch.GetElapsedTime(sample.Started).TotalMilliseconds;
                }
            }
        }

        if (!pending)
            return false;
        if (failed)
            return true;
        long lowerMedian = Median(lowerBounds);
        return lowerMedian > bestMedian || (lowerMedian == bestMedian && !winsTie);
    }

    private static long Median(long[] values)
    {
        Array.Sort(values);
        int middle = values.Length / 2;
        return values.Length % 2 == 0 ? (values[middle - 1] + values[middle] + 1) / 2 : values[middle];
    }

    internal static int Choose(IReadOnlyList<Summary> results)
    {
        int selected = -1;
        for (int i = 0; i < results.Count; i++)
        {
            var current = results[i];
            if (current.StoppedEarly || current.Successes < MinimumSuccessfulRounds || current.Median is null)
                continue;
            if (selected < 0 || current.Successes > results[selected].Successes
                || (current.Successes == results[selected].Successes && current.Median < results[selected].Median))
                selected = i;
        }
        return selected;
    }

    private static async Task MeasureAsync(HttpClient client, string url, Sample sample, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(4));
        lock (sample)
            sample.Started = Stopwatch.GetTimestamp();

        try
        {
            if (cancellation.IsCancellationRequested)
                return;
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            lock (sample)
                sample.Result = response.IsSuccessStatusCode
                    ? new Probe((long)Stopwatch.GetElapsedTime(sample.Started).TotalMilliseconds, "")
                    : new Probe(null, $"HTTP {(int)response.StatusCode}");
        }
        catch (OperationCanceledException)
        {
            if (!cancellation.IsCancellationRequested)
                lock (sample)
                    sample.Result = new Probe(null, T("逾時"));
        }
        catch (HttpRequestException)
        {
            lock (sample)
                sample.Result = new Probe(null, T("連線失敗"));
        }
    }
}
