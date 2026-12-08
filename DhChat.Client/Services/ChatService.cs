using System.Numerics;
using DhCrypto;
using Microsoft.AspNetCore.SignalR.Client;

namespace DhChat.Client.Services;

public class PeerSession
{
    public required UserInfo User { get; init; }
    public required BigInteger SharedSecret { get; init; }   // K
    public required byte[] AesKey { get; init; }             // SHA256(K)
}

public class ChatService
{
    private HubConnection? connection;
    private DiffieHellman? dh;
    private readonly Dictionary<string, PeerSession> peers = new();

    public DiffieHellman? Dh => dh;

    public event Action? PeersChanged;
    public event Action<string, string, string>? MessageReceived;

    public async Task ConnectAsync(string serverUrl, string userName)
    {
        connection = new HubConnectionBuilder()
            .WithUrl(serverUrl)
            .Build();

        connection.On<List<UserInfo>>("UsersUpdated", OnUsersUpdated);
        connection.On<string, string>("ReceiveMessage", OnReceiveMessage);

        await connection.StartAsync();

        DhParametersDto p = await connection.InvokeAsync<DhParametersDto>("GetParameters");
        dh = new DiffieHellman(BigInteger.Parse(p.Q), BigInteger.Parse(p.A));

        await connection.InvokeAsync("Join", userName, dh.PublicKey.ToString());
    }

    public List<PeerSession> GetPeers()
    {
        lock (peers)
        {
            return peers.Values.ToList();
        }
    }

    public async Task<List<(string Name, string Packet)>> SendToAllAsync(string text)
    {
        var sent = new List<(string Name, string Packet)>();

        foreach (PeerSession peer in GetPeers())
        {
            byte[] encrypted = AesHelper.Encrypt(text, peer.AesKey);
            string packet = Convert.ToBase64String(encrypted);

            await connection!.InvokeAsync("SendMessage", peer.User.ConnectionId, packet);
            sent.Add((peer.User.Name, packet));
        }
        return sent;
    }

    private void OnUsersUpdated(List<UserInfo> users)
    {
        if (dh == null)
            return;

        lock (peers)
        {
            peers.Clear();
            foreach (UserInfo user in users)
            {
                if (user.ConnectionId == connection!.ConnectionId)
                    continue;

                BigInteger peerY = BigInteger.Parse(user.PublicKey);
                BigInteger k = dh.ComputeSharedSecret(peerY);

                peers[user.ConnectionId] = new PeerSession
                {
                    User = user,
                    SharedSecret = k,
                    AesKey = AesHelper.DeriveKey(k)
                };
            }
        }
        PeersChanged?.Invoke();
    }

    private void OnReceiveMessage(string fromConnectionId, string packetBase64)
    {
        PeerSession? peer;
        lock (peers)
        {
            peers.TryGetValue(fromConnectionId, out peer);
        }
        if (peer == null)
            return;

        string text = AesHelper.Decrypt(Convert.FromBase64String(packetBase64), peer.AesKey);
        MessageReceived?.Invoke(peer.User.Name, text, packetBase64);
    }
}