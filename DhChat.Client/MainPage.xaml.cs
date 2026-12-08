using DhChat.Client.ViewModels;

namespace DhChat.Client;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();
        BindingContext = new MainViewModel();
    }
}