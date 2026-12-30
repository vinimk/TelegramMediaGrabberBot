namespace TelegramMediaGrabberBot.Config;

public static class DotEnvConfiguration
{
    public static void Load(string? path = null)
    {
        path ??= Path.Combine(Directory.GetCurrentDirectory(), ".env");
        if (!File.Exists(path))
        {
            return;
        }

        foreach (string line in File.ReadLines(path))
        {
            string trimmedLine = line.Trim();
            if (trimmedLine.Length == 0 || trimmedLine.StartsWith('#'))
            {
                continue;
            }

            int separator = trimmedLine.IndexOf('=');
            if (separator <= 0)
            {
                throw new InvalidDataException("Invalid .env line; expected KEY=VALUE.");
            }

            string key = trimmedLine[..separator].Trim();
            string value = trimmedLine[(separator + 1)..].Trim();
            if (key.Length == 0)
            {
                throw new InvalidDataException("Invalid .env line; key cannot be empty.");
            }

            if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
            {
                value = value[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\");
            }
            else if (value.Length >= 2 && value[0] == '\'' && value[^1] == '\'')
            {
                value = value[1..^1];
            }

            if (Environment.GetEnvironmentVariable(key) is null)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }
}
