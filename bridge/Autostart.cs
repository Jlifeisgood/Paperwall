using System.Security;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

// Autostart: a logon task in Task Scheduler, plus the ordinary Run entry (a mutex keeps a single instance).
// The task is created from XML: the plain "schtasks /Create" command leaves a 72-hour limit and "stop on battery" switched on.
static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "Pepel-wallpaper", RunNameOld = "Пепел-обои", TaskName = "Paperwall";

    public static bool IsOn()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) if (k?.GetValue(RunName) != null || k?.GetValue(RunNameOld) != null) return true;
        return Schtasks($"/Query /TN \"{TaskName}\"") == 0;
    }
    // args: empty for the installed version, "--run ..." when started from the project folder
    public static bool Enable(string args)
    {
        var exe = Environment.ProcessPath!;
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) { k.DeleteValue(RunNameOld, false); k.SetValue(RunName, $"\"{exe}\" {args}".TrimEnd()); }
        var me = WindowsIdentity.GetCurrent(); string E(string s) => SecurityElement.Escape(s)!;
        var xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{E(me.Name)}</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>
              <Principals><Principal id="Author"><UserId>{me.User!.Value}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>5</Priority>
              </Settings>
              <Actions Context="Author"><Exec><Command>{E(exe)}</Command>{(args == "" ? "" : $"<Arguments>{E(args)}</Arguments>")}</Exec></Actions>
            </Task>
            """;
        var f = Path.Combine(Path.GetTempPath(), $"paperwall-task-{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(f, xml, Encoding.Unicode);
            int code = Schtasks($"/Create /TN \"{TaskName}\" /XML \"{f}\" /F");
            Program.Log(code == 0 ? "autostart on" : $"autostart: the task was not created (code {code}), only the Run entry is set");
            return code == 0;
        }
        catch (Exception e) { Program.Log("autostart: error " + e.Message); return false; }
        finally { try { File.Delete(f); } catch { } }
    }
    public static bool Disable()
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) { k.DeleteValue(RunName, false); k.DeleteValue(RunNameOld, false); }
        bool ok = Schtasks($"/Query /TN \"{TaskName}\"") != 0 || Schtasks($"/Delete /TN \"{TaskName}\" /F") == 0;
        Program.Log(ok ? "autostart off" : "autostart: the task was not deleted");
        return ok;
    }
    static int Schtasks(string args)
    {
        try
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Safe.Sys, "schtasks.exe"), args) { CreateNoWindow = true, UseShellExecute = false });
            return p != null && p.WaitForExit(8000) ? p.ExitCode : -1;
        }
        catch (Exception e) { Program.Log("schtasks: " + e.Message); return -1; }
    }
}
