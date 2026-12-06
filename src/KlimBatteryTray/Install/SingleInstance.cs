using System;
using System.Diagnostics;
using System.Management;
using System.Threading;

namespace KlimBatteryTray.Install
{
    /// <summary>
    /// One running instance per user session. Starting a new one (same or newer version) replaces the
    /// running one: it is asked to quit through a named event; if it does not, it is terminated.
    /// </summary>
    internal sealed class SingleInstance : IDisposable
    {
        private readonly Mutex mutex;
        private readonly bool isTest;
        private bool owned;

        public EventWaitHandle QuitRequested { get; }

        public SingleInstance(bool isTest)
        {
            this.isTest = isTest;
            string name = AppInfo.Id + (isTest ? "-test" : "");
            mutex = new Mutex(false, @"Local\" + name);
            QuitRequested = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\" + name + "-quit");
        }

        /// <summary>Takes ownership, closing any instance already running. Returns false if impossible.</summary>
        public bool AcquireReplacingExisting()
        {
            if (!TryAcquire(0))
            {
                Log.Info("An instance is already running: asking it to quit");
                QuitRequested.Set();
                if (!TryAcquire(5000))
                {
                    KillOtherInstances(isTest);
                    if (!TryAcquire(5000))
                    {
                        Log.Error("Could not replace the running instance");
                        return false;
                    }
                }
            }
            QuitRequested.Reset();
            return true;
        }

        /// <summary>Used by the installer: closes the running instance (if any) and waits until it is gone.</summary>
        public static void ShutdownRunning(bool includeTest)
        {
            using (var main = new SingleInstance(false))
            {
                if (main.AcquireReplacingExisting()) main.Release();
            }
            if (includeTest)
            {
                using (var test = new SingleInstance(true))
                {
                    if (test.AcquireReplacingExisting()) test.Release();
                }
            }
        }

        private bool TryAcquire(int timeoutMs)
        {
            try
            {
                owned = mutex.WaitOne(timeoutMs);
            }
            catch (AbandonedMutexException)
            {
                owned = true;   // the previous owner was killed: the mutex is ours
            }
            return owned;
        }

        private void Release()
        {
            if (!owned) return;
            try
            {
                mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // not owned by this thread
            }
            owned = false;
        }

        /// <summary>Last resort for an instance that does not answer the quit event.</summary>
        private static void KillOtherInstances(bool test)
        {
            int self = Process.GetCurrentProcess().Id;
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = '" + AppInfo.ExeName + "'"))
                {
                    foreach (ManagementObject p in searcher.Get())
                    {
                        using (p)
                        {
                            int pid = Convert.ToInt32(p["ProcessId"]);
                            string commandLine = p["CommandLine"] as string ?? "";
                            if (pid == self) continue;
                            if (commandLine.IndexOf("--install", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                commandLine.IndexOf("--update", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                commandLine.IndexOf("--uninstall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                commandLine.IndexOf("--diag", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            bool isTestProcess = commandLine.IndexOf("--demo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                 commandLine.IndexOf("--simulate", StringComparison.OrdinalIgnoreCase) >= 0;
                            if (isTestProcess != test) continue;
                            Log.Info($"Terminating unresponsive instance (PID {pid})");
                            try
                            {
                                Process.GetProcessById(pid).Kill();
                            }
                            catch (Exception ex)
                            {
                                Log.Error($"Could not terminate PID {pid}", ex);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Listing running instances failed", ex);
            }
        }

        public void Dispose()
        {
            Release();
            mutex.Dispose();
            QuitRequested.Dispose();
        }
    }
}
