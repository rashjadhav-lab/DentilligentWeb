namespace ClientPortal.Api.Configuration;

/// <summary>
/// Loads KEY=VALUE pairs from a local .env file into process environment variables.
/// Development convenience only: existing environment variables always win, and the file is git-ignored.
/// </summary>
public static class DotEnv
{
    public static void LoadIfPresent(string path)
    {
        if (!File.Exists(path)) return;
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var idx = line.IndexOf('=');
            if (idx <= 0) continue;
            var key = line[..idx].Trim();
            var value = line[(idx + 1)..].Trim().Trim('"');
            if (Environment.GetEnvironmentVariable(key) is null)
                Environment.SetEnvironmentVariable(key, value);
        }
    }
}
