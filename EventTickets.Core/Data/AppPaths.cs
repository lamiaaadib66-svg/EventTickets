namespace EventTickets.Core.Data;

/// <summary>Dossiers partagés par le back-office et le front-office (base, images, logs).</summary>
public static class AppPaths
{
    public static string DataDir
    {
        get
        {
            var d = Environment.GetEnvironmentVariable("EVENTTICKETS_DATA")
                    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EventTickets");
            Directory.CreateDirectory(d);
            return d;
        }
    }
    public static string DbFile => Path.Combine(DataDir, "tickets.db");
    public static string UploadsDir => Sub("uploads");
    public static string LogsDir => Sub("logs");
    private static string Sub(string n) { var p = Path.Combine(DataDir, n); Directory.CreateDirectory(p); return p; }
}
