using Microsoft.Data.SqlClient;
using TrainReservation.Client.Data;
using TrainReservation.Client.Forms;

namespace TrainReservation.Client;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) =>
            MessageBox.Show("Unexpected error:\n" + e.Exception.Message, "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);

        try
        {
            Application.UseWaitCursor = true;
            DatabaseSetup.EnsureReady();
        }
        catch (SqlException ex)
        {
            MessageBox.Show(Db.GetMessage(ex) + "\n\nDetails: " + ex.Message, "Database setup failed",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        catch (FileNotFoundException ex)
        {
            MessageBox.Show(ex.Message, "Database setup failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            Application.UseWaitCursor = false;
        }

        Application.Run(new LoginForm());
    }
}
