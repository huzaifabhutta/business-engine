using System.ComponentModel;
using System.IO;
using System.ServiceProcess;
using App.Desk.Control;

namespace App.Windows.Running;

/// <summary>The service of Windows that runs the system. The setup allows everyone at this computer to start and stop it.</summary>
/// <param name="name">Its name.</param>
internal sealed class SiteService(string name) : ISiteService
{
    /// <summary>Longer than a large database needs at the start.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    public SiteState? Read()
    {
        using var service = Find();
        return service?.Status switch
        {
            null => null,
            ServiceControllerStatus.Running => SiteState.Running,
            ServiceControllerStatus.Stopped => SiteState.Stopped,
            _ => SiteState.Changing,
        };
    }

    public void TurnOn() => Change(ServiceControllerStatus.Running, s => s.Start());

    public void TurnOff() => Change(ServiceControllerStatus.Stopped, s => s.Stop());

    private void Change(ServiceControllerStatus wanted, Action<ServiceController> change)
    {
        try
        {
            using var service = Find();
            if (service is null || service.Status == wanted) return;
            change(service);
            service.WaitForStatus(wanted, Patience);
        }
        catch (Exception problem) when (problem is InvalidOperationException or Win32Exception or System.ServiceProcess.TimeoutException)
        {
            throw new IOException($"Windows could not do that. {(problem.InnerException ?? problem).Message}", problem);
        }
    }

    private ServiceController? Find()
    {
        ServiceController? found = null;
        foreach (var service in ServiceController.GetServices())
        {
            if (service.ServiceName == name) found = service;
            else service.Dispose();
        }

        return found;
    }
}
