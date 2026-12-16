using System.Diagnostics;
using System.IO;
using System.Net.Http;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

/// <summary>Exercise the real verified optional worker. Never captures any windows or sends prompts.</summary>
internal static class GrounderAudit
{
    public static async Task Run(Report report, string folder, bool rangesOnly)
    {
        if (!GrounderPack.Available(folder))
            throw new InvalidOperationException("Run tools/fetch_grounder.py --model owl first.");

        var clock = Stopwatch.StartNew();
        void Test(string name, bool ok)
        {
            report.Record("Pack lifecycle", name, "pass", ok ? "pass" : "fail", ok, clock.Elapsed.TotalMilliseconds);
            clock.Restart();
        }

        if (rangesOnly)
        {
            report.Note("Explicit network probe. Resume the last two ranges from the pinned origins, verify the complete SHA-256. No prompts or screenshots.");
            using var client = new HttpClient();
            foreach (var part in GrounderPack.Required(GrounderPack.Default))
            {
                await using var original = File.OpenRead(Path.Combine(folder, part.Name));
                string scratch = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
                await using var staging = new FileStream(scratch, FileMode.CreateNew, FileAccess.ReadWrite,
                    FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
                await original.CopyToAsync(staging);
                const int chunk = 256 * 1024;
                staging.SetLength(part.Length - chunk - 15);
                var asset = new VerifiedAsset(new Uri(part.Source), part.Length, part.Hash);
                await asset.ReceiveAsync(client, staging, new Progress<int>(), default, chunk);
                Test("Resume " + part.Name, staging.Length == part.Length);
            }
            report.Failed |= report.Samples.Any(s => !s.Passed);
            return;
        }

        var worker = new LocalGrounder(folder);
        try
        {
            var sensitive = await worker.AdviseAsync(new("My password"), new Scene([]), default);
            Test("Private frame bypasses startup", sensitive.Kind == GuideKind.Review && worker.RuntimeDirectory == null);
            var startup = worker.WarmUpAsync();
            worker.Dispose();
            try { await startup; }
            catch (OperationCanceledException) { }
            await worker.Cleanup;
            Test("Cancel while opening", !Directory.Exists(worker.RuntimeDirectory));
        }
        finally
        {
            worker.Dispose();
            await worker.Cleanup;
        }

        worker = new LocalGrounder(folder);
        try
        {
            var coach = await worker.WarmUpAsync();
            using var process = Process.GetProcessById(worker.WorkerId);
            Test("Worker ready without inference", !process.HasExited && coach.RequestCount == 0);
            worker.Dispose();
            await worker.Cleanup;
            Test("Exit and remove private runtime", process.HasExited && !Directory.Exists(worker.RuntimeDirectory) &&
                GrounderPack.Available(folder));
        }
        finally
        {
            worker.Dispose();
            await worker.Cleanup;
        }
        report.Failed |= report.Samples.Any(s => !s.Passed);
    }
}
