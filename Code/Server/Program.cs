using System;
using System.Windows.Forms;
using Chat.Server.Accounts;
using Chat.Server.Forms;

namespace Chat.Server;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (AccountProvisioningCli.TryHandle(args, out int exitCode))
        {
            return exitCode;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new ServerForm());
        return 0;
    }
}