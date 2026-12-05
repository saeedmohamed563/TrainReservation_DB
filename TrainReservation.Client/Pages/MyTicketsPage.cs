using System.Data;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Data;
using TrainReservation.Client.Models;
using TrainReservation.Client.Services;
using TrainReservation.Client.UI;

namespace TrainReservation.Client.Pages;

public partial class MyTicketsPage : UserControl
{
    private readonly BindingSource bindingSource = new BindingSource();

    public MyTicketsPage()
    {
        InitializeComponent();
        Theme.StyleGrid(dgv);
        dgv.DataSource = bindingSource;
        cboWhen.SelectedIndex = 1;
    }

    private void Filter_Changed(object sender, EventArgs e)
    {
        if (cboWhen.SelectedIndex < 0) return;
        string search = txtSearch.Text.Trim();

        DataTable table;
        try
        {
            table = TicketData.GetForPassenger(Session.CurrentUser.Id, cboWhen.SelectedIndex, search, DateTime.Now);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }

        bindingSource.DataSource = table;
        dgv.Columns["Id"].Visible = false;
        dgv.Columns["Departs"].DefaultCellStyle.Format = "ddd dd MMM yyyy  HH:mm";
        dgv.Columns["Price"].DefaultCellStyle.Format = "N2";
        dgv.Tag = search != "" ? "No tickets match your search."
                : cboWhen.SelectedIndex == 1 ? "No upcoming tickets. Open Book a Ticket to find a train."
                : "No tickets here yet.";

        decimal total = 0;
        foreach (DataRow row in table.Rows) total += (decimal)row["Price"];
        lblTotal.Text = $"{table.Rows.Count} tickets · {total:N2} EGP";
        btnPrint.Enabled = btnCancel.Enabled = table.Rows.Count > 0;
    }

    private void dgv_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0) btnPrint_Click(sender, e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (dgv.Focused && dgv.CurrentRow != null && keyData is Keys.Enter or Keys.Delete)
        {
            (keyData == Keys.Enter ? btnPrint : btnCancel).PerformClick();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void btnCancel_Click(object sender, EventArgs e)
    {
        if (dgv.CurrentRow?.DataBoundItem is not DataRowView row)
        {
            Theme.Warn("Select a ticket first.");
            return;
        }
        int id = (int)row["Id"];
        string code = row["Ticket"].ToString();
        DateTime departs = (DateTime)row["Departs"];
        if (departs <= DateTime.Now)
        {
            Theme.Warn("This train has already departed, so the ticket can't be cancelled.");
            return;
        }
        if (!Theme.Confirm($"Cancel ticket {code} ({row["From"]} → {row["To"]}, {departs:dd MMM HH:mm})?\n\nYour seat will be released.")) return;

        decimal refund;
        try
        {
            refund = TicketData.Cancel(id, Session.CurrentUser.Id);
        }
        catch (BusinessException ex)
        {
            Theme.Warn(ex.Message);
            Filter_Changed(sender, e);
            return;
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        Filter_Changed(sender, e);
        Theme.Info($"Ticket {code} cancelled. {refund:N2} EGP will be refunded.");
    }

    private void btnPrint_Click(object sender, EventArgs e)
    {
        if (dgv.CurrentRow?.DataBoundItem is not DataRowView row)
        {
            Theme.Warn("Select a ticket first.");
            return;
        }
        try
        {
            var tickets = TicketData.GetByIds(new List<int> { (int)row["Id"] });
            if (tickets.Count == 0)
            {
                Theme.Warn("This ticket no longer exists.");
                return;
            }
            TicketPrinter.Preview(tickets, this);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
        }
    }
}
