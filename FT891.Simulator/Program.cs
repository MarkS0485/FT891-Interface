using System;

namespace FT891.Simulator
{
    internal static class Program
    {
        private static void Main(string[] args)
        {
            int port = 4000;
            if (args.Length > 0 && !int.TryParse(args[0], out port))
            {
                Console.Error.WriteLine($"Invalid port '{args[0]}'. Usage: FT891.Simulator [port]");
                return;
            }

            var server = new SimulatorServer(port);
            server.Start();

            Console.WriteLine("FT-891 CAT simulator running. Connect a client (default baud-equivalent TCP).");
            Console.WriteLine("Press Ctrl+C or Enter to stop.");

            Console.CancelKeyPress += (_, e) => { e.Cancel = true; server.Stop(); };
            Console.ReadLine();

            server.Stop();
        }
    }
}
