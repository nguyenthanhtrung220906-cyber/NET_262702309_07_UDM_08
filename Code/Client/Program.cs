using System;
using System.Windows.Forms;
using Chat.Client.Forms;

namespace Chat.Client;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new LoginForm());
    }
}