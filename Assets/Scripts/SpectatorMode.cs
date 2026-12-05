using System;

/// <summary>
/// Розбір аргументів командного рядка для режиму спостерігача.
/// Приклад: 404TillDawn.exe -spectator 192.168.1.10
/// </summary>
public static class SpectatorMode
{
    public static bool Enabled { get; private set; }
    public static string Host { get; private set; } = "127.0.0.1";
    public static int Port { get; private set; } = LanProtocol.DefaultPort;

    static bool _parsed;

    public static void Parse()
    {
        if (_parsed)
            return;
        _parsed = true;

        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (Is(arg, "-spectator") || Is(arg, "--spectator"))
            {
                Enabled = true;
                if (i + 1 < args.Length && !args[i + 1].StartsWith("-"))
                    Host = args[i + 1];
            }
            else if ((Is(arg, "-spectatorPort") || Is(arg, "--spectator-port")) && i + 1 < args.Length)
            {
                int port;
                if (int.TryParse(args[i + 1], out port) && port > 0 && port < 65536)
                    Port = port;
            }
        }
    }

    static bool Is(string value, string expected)
    {
        return string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
    }
}
