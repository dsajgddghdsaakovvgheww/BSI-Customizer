namespace ForgeX.Core;

public sealed class CommandLineOptions
{
    public bool Preview { get; private set; }
    public string? CaptureDir { get; private set; }
    public bool CaptureAll { get; private set; }

    public static CommandLineOptions Parse(string[] args)
    {
        var o = new CommandLineOptions();
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--preview":
                    o.Preview = true;
                    break;
                case "--capture":
                    o.CaptureDir = i + 1 < args.Length ? args[++i] : "screenshots";
                    break;
                case "--capture-all":
                    o.CaptureAll = true;
                    break;
            }
        }
        return o;
    }
}
