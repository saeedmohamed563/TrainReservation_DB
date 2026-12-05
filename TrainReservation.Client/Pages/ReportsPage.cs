using System.Data;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Data;
using TrainReservation.Client.UI;

namespace TrainReservation.Client.Pages;

public partial class ReportsPage : UserControl
{
    private record Report(ReportSummary Summary, DataSet Charts);

    public ReportsPage()
    {
        InitializeComponent();
        dtpFrom.Value = DateTime.Today.AddDays(-14);
        dtpTo.Value = DateTime.Today.AddDays(6);
    }

    private void ReportsPage_Load(object sender, EventArgs e) => btnRefresh_Click(sender, e);

    private async void btnRefresh_Click(object sender, EventArgs e)
    {
        DateTime from = dtpFrom.Value.Date, to = dtpTo.Value.Date.AddDays(1);
        if (from >= to) { Theme.Warn("'From' must be before 'To'."); return; }

        btnRefresh.Enabled = false;
        progress.Visible = true;
        lblStatus.Text = "Building report...";
        try
        {
            var report = await Task.Run(() => new Report(ReportData.GetSummary(from, to), ReportData.GetCharts(from, to)));
            if (IsDisposed) return;

            var s = report.Summary;
            lblSummary.Text = $"Tickets sold: {s.Tickets:N0}      Revenue: {s.Revenue:N2} EGP      Average occupancy: {s.AvgOccupancy:P0}      Cancelled: {s.Cancelled:N0} ({s.Refunded:N2} EGP refunded)";
            chartRevenue.SetData(ToPoints(report.Charts.Tables["ByRoute"], false));
            chartClass.SetData(ToPoints(report.Charts.Tables["ByClass"], false));
            chartDaily.SetData(ToPoints(report.Charts.Tables["ByDay"], true));
            chartOccupancy.SetData(ToPoints(report.Charts.Tables["ByTrain"], false));
            lblStatus.Text = $"Updated {DateTime.Now:HH:mm:ss}";
        }
        catch (SqlException ex)
        {
            if (!IsDisposed) lblStatus.Text = "Failed: " + Db.GetMessage(ex);
        }
        finally
        {
            if (!IsDisposed)
            {
                btnRefresh.Enabled = true;
                progress.Visible = false;
            }
        }
    }

    private static List<(string, double)> ToPoints(DataTable table, bool labelIsDate)
    {
        var points = new List<(string, double)>();
        foreach (DataRow row in table.Rows)
        {
            string label = labelIsDate ? ((DateTime)row["Day"]).ToString("ddd dd/MM") : row["Label"].ToString();
            double value = row["Value"] == DBNull.Value ? 0 : Convert.ToDouble(row["Value"]);
            points.Add((label, value));
        }
        return points;
    }
}
