using System;
using System.Windows.Forms;
using Chat.Server.Forms;

namespace Chat.Server;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new ServerForm());
    }
}