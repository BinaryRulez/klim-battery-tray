using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace KlimBatteryTray.Install
{
    /// <summary>Start menu shortcut, so the app can be started again after "Quit".</summary>
    internal static class Shortcut
    {
        public static string StartMenuPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppInfo.DisplayName + ".lnk");

        public static void Create(string targetExe)
        {
            object shell = null, link = null;
            try
            {
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                shell = Activator.CreateInstance(shellType);
                link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { StartMenuPath });
                var linkType = link.GetType();
                linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { targetExe });
                linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Path.GetDirectoryName(targetExe) });
                linkType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, link, new object[] { targetExe + ",0" });
                linkType.InvokeMember("Description", BindingFlags.SetProperty, null, link,
                                      new object[] { "Battery level of the KLIM Blaze Pro mouse in the notification area" });
                linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            }
            catch (Exception ex)
            {
                Log.Error("Creating the Start menu shortcut failed", ex);
            }
            finally
            {
                if (link != null && Marshal.IsComObject(link)) Marshal.ReleaseComObject(link);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
            }
        }

        public static void Delete()
        {
            try
            {
                if (File.Exists(StartMenuPath)) File.Delete(StartMenuPath);
            }
            catch (Exception ex)
            {
                Log.Error("Deleting the Start menu shortcut failed", ex);
            }
        }
    }
}
