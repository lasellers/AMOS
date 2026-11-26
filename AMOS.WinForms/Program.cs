namespace AMOS.WinForms;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, eventArgs) =>
        {
            ShowError(eventArgs.Exception);
            Application.Exit();
        };

        try
        {
            Application.Run(new MainForm());
        }
        catch (Exception exception)
        {
            ShowError(exception);
        }
    }

    private static void ShowError(Exception exception)
    {
        MessageBox.Show(
            exception.ToString(),
            "A-MOS could not run",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}