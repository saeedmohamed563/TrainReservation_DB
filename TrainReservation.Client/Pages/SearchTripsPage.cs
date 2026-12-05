using System.Data;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Data;
using TrainReservation.Client.Forms;
using TrainReservation.Client.Models;
using TrainReservation.Client.Services;
using TrainReservation.Client.UI;

namespace TrainReservation.Client.Pages;

public partial class SearchTripsPage : UserControl
{
    private readonly BindingSource bindingSource = new BindingSource();
    private int fromStationId, toStationId;
    private string fromName = "", toName = "";
    private SeatClass seatClass;

    public SearchTripsPage()
    {
        InitializeComponent();
        Theme.StyleGrid(dgv);
        dgv.DataSource = bindingSource;

        try
        {
            cboFrom.DisplayMember = "Name";
            cboFrom.ValueMember = "StationId";
            cboFrom.DataSource = StationData.GetAll();
            cboTo.DisplayMember = "Name";
            cboTo.ValueMember = "StationId";
            cboTo.DataSource = StationData.GetAll();
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
        }

        int cairo = cboFrom.FindString("Cairo");
        int alexandria = cboTo.FindString("Alexandria");
        if (cairo >= 0) cboFrom.SelectedIndex = cairo;
        if (alexandria >= 0) cboTo.SelectedIndex = alexandria;

        cboClass.DataSource = Enum.GetValues<SeatClass>();
        cboClass.SelectedItem = SeatClass.Second;
        dtpDate.MinDate = DateTime.Today;
        dgv.Tag = "Choose your stations and date, then press Enter or Search trains.";
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Enter && ActiveControl is not Button && ActiveControl is not ComboBox { DroppedDown: true })
        {
            if (dgv.Focused && dgv.CurrentRow != null) btnBook.PerformClick(); else btnSearch.PerformClick();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void btnSwap_Click(object sender, EventArgs e)
    {
        var from = cboFrom.SelectedValue;
        cboFrom.SelectedValue = cboTo.SelectedValue;
        cboTo.SelectedValue = from;
    }

    private void btnSearch_Click(object sender, EventArgs e)
    {
        if (cboFrom.SelectedValue is not int fromId || cboTo.SelectedValue is not int toId)
        {
            Theme.Warn("Choose both stations.");
            return;
        }
        if (fromId == toId)
        {
            Theme.Warn("Departure and arrival stations must be different.");
            return;
        }
        fromStationId = fromId;
        toStationId = toId;
        fromName = ((DataRowView)cboFrom.SelectedItem)["Name"].ToString();
        toName = ((DataRowView)cboTo.SelectedItem)["Name"].ToString();
        seatClass = (SeatClass)cboClass.SelectedItem;
        RunSearch();
    }

    private void RunSearch()
    {
        DataTable table;
        try
        {
            table = TicketData.SearchTrips(fromStationId, toStationId, seatClass, dtpDate.Value.Date, DateTime.Now);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }

        table.Columns.Add("Duration", typeof(string));
        foreach (DataRow row in table.Rows)
            row["Duration"] = TimeSpan.FromMinutes((int)row["Minutes"]).ToString(@"h\h\ mm\m");

        bindingSource.DataSource = table;
        dgv.Tag = "No trains found. Try another date, or swap the stations.";
        foreach (string hidden in new[] { "Id", "FromStopId", "ToStopId", "FromKm", "ToKm", "CoachCount", "SeatsPerCoach", "Minutes" })
            dgv.Columns[hidden].Visible = false;
        dgv.Columns["Departs"].DefaultCellStyle.Format = "HH:mm";
        dgv.Columns["Arrives"].DefaultCellStyle.Format = "HH:mm";
        dgv.Columns["Duration"].DisplayIndex = 4;
        dgv.Columns["Km"].HeaderText = "Distance (km)";
        dgv.Columns["Fare"].HeaderText = "Fare (EGP)";
        dgv.Columns["Fare"].DefaultCellStyle.Format = "N2";
        dgv.Columns["FreeSeats"].HeaderText = "Free seats";

        lblResult.Text = table.Rows.Count == 0
            ? $"No trains from {fromName} to {toName} on {dtpDate.Value:dd MMM}. Try another date."
            : $"{table.Rows.Count} train(s) found · {seatClass} class";
        btnBook.Enabled = table.Rows.Count > 0;
    }

    private void dgv_SelectionChanged(object sender, EventArgs e) => btnBook.Enabled = dgv.CurrentRow != null;

    private void dgv_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0) btnBook_Click(sender, e);
    }

    private void btnBook_Click(object sender, EventArgs e)
    {
        if (dgv.CurrentRow?.DataBoundItem is not DataRowView row) return;

        if ((int)row["FreeSeats"] <= 0)
        {
            Theme.Warn($"No free {seatClass} seats on this train. Try another class or train.");
            return;
        }

        var request = new BookingRequest
        {
            TripId = (int)row["Id"],
            FromStopId = (int)row["FromStopId"],
            ToStopId = (int)row["ToStopId"],
            FromKm = (int)row["FromKm"],
            ToKm = (int)row["ToKm"],
            Class = seatClass,
            CoachCount = (int)row["CoachCount"],
            SeatsPerCoach = (int)row["SeatsPerCoach"],
            TrainText = row["Train"].ToString(),
            FromName = fromName,
            ToName = toName,
            Departs = (DateTime)row["Departs"],
            Arrives = (DateTime)row["Arrives"]
        };

        List<TicketInfo> tickets;
        using (var form = new SeatSelectionForm(request))
        {
            if (form.ShowDialog(this) != DialogResult.OK) return;
            tickets = form.BookedTickets;
        }
        RunSearch();
        string codes = string.Join(", ", tickets.Select(t => t.Code));
        if (Theme.Confirm($"{(tickets.Count > 1 ? "Tickets" : "Ticket")} {codes} booked!\n\nDo you want to print {(tickets.Count > 1 ? "them" : "it")} now?"))
            TicketPrinter.Preview(tickets, this);
    }
}
