namespace WViewer.Data.Interfaces
{
    public interface IPowerManagementService
    {
        void PreventSleep();
        void AllowSleep();
    }
}
