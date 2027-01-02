using System;
using System.Threading;
using System.Windows;

namespace NotchDesk
{
    public static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        public static int Main(string[] args)
        {
            bool smokeTest = false;
            bool isStartupLaunch = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--smoke-test", StringComparison.OrdinalIgnoreCase))
                        smokeTest = true;
                    else if (string.Equals(args[i], "--startup", StringComparison.OrdinalIgnoreCase))
                        isStartupLaunch = true;
                }
            }

            if (!smokeTest)
            {
                bool createdNew;
                _mutex = new Mutex(true, "Local\\NotchDesk_SingleInstance_v1", out createdNew);
                if (!createdNew)
                {
                    if (!isStartupLaunch)
                    {
                        MessageBox.Show("NotchDesk is already running. Check the top edge of your screen or the system tray.",
                            "NotchDesk", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    return 0;
                }
            }

            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                {
                    e.Handled = true;
                    if (!smokeTest)
                    {
                        MessageBox.Show("Unexpected error: " + e.Exception.Message, "NotchDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                };

                MainWindow win = new MainWindow(smokeTest);
                if (smokeTest)
                {
                    int built = win.SmokeVerifyAllModules();
                    win.Cleanup();
                    Console.WriteLine("SMOKE_OK modules=" + built);
                    return 0;
                }

                win.Show();
                app.Run();
                return 0;
            }
            catch (Exception ex)
            {
                if (smokeTest)
                {
                    Console.Error.WriteLine("SMOKE_FAIL: " + ex.ToString());
                    return 1;
                }
                MessageBox.Show("Failed to start NotchDesk: " + ex.Message, "NotchDesk", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
            finally
            {
                if (_mutex != null)
                {
                    try { _mutex.ReleaseMutex(); } catch { }
                    _mutex.Dispose();
                }
            }
        }
    }
}
