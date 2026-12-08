using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using DhChat.Client.Services;

namespace DhChat.Client.ViewModels;

public record PeerDebugInfo(string Name, string PublicKey, string SharedSecret, string AesKey);

public class MainViewModel : INotifyPropertyChanged
{
    private readonly ChatService chat = new();

    private string serverUrl = "http://localhost:5000/chat";
    private string userName = "";
    private string messageText = "";
    private string myInfo = "Not connected";
    private bool isConnected;

    public ObservableCollection<string> Messages { get; } = new();
    public ObservableCollection<PeerDebugInfo> Peers { get; } = new();

    public Command ConnectCommand { get; }
    public Command SendCommand { get; }

    public MainViewModel()
    {
        ConnectCommand = new Command(async () => await ConnectAsync(), () => !IsConnected);
        SendCommand = new Command(async () => await SendAsync(), () => IsConnected);

        chat.PeersChanged += OnPeersChanged;
        chat.MessageReceived += OnMessageReceived;
    }

    public string ServerUrl
    {
        get => serverUrl;
        set => SetField(ref serverUrl, value);
    }

    public string UserName
    {
        get => userName;
        set => SetField(ref userName, value);
    }

    public string MessageText
    {
        get => messageText;
        set => SetField(ref messageText, value);
    }

    public string MyInfo
    {
        get => myInfo;
        set => SetField(ref myInfo, value);
    }

    public bool IsConnected
    {
        get => isConnected;
        set
        {
            if (SetField(ref isConnected, value))
            {
                ConnectCommand.ChangeCanExecute();
                SendCommand.ChangeCanExecute();
            }
        }
    }

    private async Task ConnectAsync()
    {
        if (string.IsNullOrWhiteSpace(UserName))
        {
            Messages.Add("[ERROR] Enter your name");
            return;
        }

        try
        {
            await chat.ConnectAsync(ServerUrl, UserName);
            IsConnected = true;
            MyInfo = $"Q = {chat.Dh!.Q}\nA = {chat.Dh.A}\nMy Y = {chat.Dh.PublicKey}\n(X is private)";
            Messages.Add($"[INFO] Connected as {UserName}");
        }
        catch (Exception ex)
        {
            Messages.Add($"[ERROR] {ex.Message}");
        }
    }

    private async Task SendAsync()
    {
        string text = MessageText;
        if (string.IsNullOrWhiteSpace(text))
            return;

        var sent = await chat.SendToAllAsync(text);
        if (sent.Count == 0)
        {
            Messages.Add("[INFO] Nobody else is online");
            return;
        }

        Messages.Add($"Me: {text}");
        foreach (var item in sent)
            Messages.Add($"    -> {item.Name}: {item.Packet}");

        MessageText = "";
    }

    private void OnPeersChanged()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            Peers.Clear();
            foreach (PeerSession p in chat.GetPeers())
            {
                Peers.Add(new PeerDebugInfo(
                    p.User.Name,
                    p.User.PublicKey,
                    p.SharedSecret.ToString(),
                    Convert.ToHexString(p.AesKey)));
            }
        });
    }

    private void OnMessageReceived(string fromName, string text, string packet)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            Messages.Add($"{fromName}: {text}");
            Messages.Add($"    (received encrypted: {packet})");
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}