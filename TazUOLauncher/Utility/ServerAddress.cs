using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace TazUOLauncher;

/// <summary>The server's address as a player types it: a name or number, with an optional <c>:port</c>.</summary>
internal readonly record struct ServerAddress(string Host, ushort Port)
{
    private const ushort DEFAULT_PORT = 2593;
    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(6);

    public static bool TryParse(string? text, out ServerAddress address)
    {
        address = default;
        string host = (text ?? string.Empty).Trim();
        ushort port = DEFAULT_PORT;
        int colon = host.IndexOf(':');

        // More than one colon is an IPv6 address, which has no port on the end.
        if (colon >= 0 && colon == host.LastIndexOf(':'))
        {
            if (!ushort.TryParse(host[(colon + 1)..].Trim(), out port) || port == 0)
                return false;

            host = host[..colon].Trim();
        }

        if (Uri.CheckHostName(host) == UriHostNameType.Unknown)
            return false;

        address = new ServerAddress(host, port);
        return true;
    }

    /// <summary>Tells whether anything answers at the address, by opening a connection and closing it again.</summary>
    public async Task<bool> AnswersAsync()
    {
        try
        {
            using var client = new TcpClient();
            using var cancel = new CancellationTokenSource(timeout);
            await client.ConnectAsync(Host, Port, cancel.Token);
            return true;
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException)
        {
            return false;
        }
    }
}
