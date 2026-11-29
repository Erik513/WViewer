using System;
using System.Diagnostics;
using WViewer.Data.Interfaces;

namespace WViewer.Data.SystemServices
{
    public class SleepPreventer : IPowerManagementService
    {
        public void PreventSleep()
        {
            try
            {
                ErikwnkCore.SleepPreventer.PreventSleep();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to prevent sleep: {ex.Message}");
            }
        }

        public void AllowSleep()
        {
            try
            {
                ErikwnkCore.SleepPreventer.AllowSleep();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to allow sleep: {ex.Message}");
            }
        }
    }
}
