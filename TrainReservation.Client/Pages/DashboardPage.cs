using System.Data;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Data;
using TrainReservation.Client.Models;
using TrainReservation.Client.Services;
using TrainReservation.Client.UI;

namespace TrainReservation.Client.Pages;

public partial class DashboardPage : UserControl
{
    private readonly BindingSource bindingSource = new BindingSource();
    private TicketInfo nextTicket;

    public DashboardPage()
    {
        InitializeComponent();
        Theme.StyleGrid(dgv);
        dgv.DataSource = bindingSource;
        var now = DateTime.Now;
        var user = Session.CurrentUser;

        try
        {
            if (user.Role == UserRole.Admin) LoadAdmin(now); else LoadPassenger(user, now);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
        }
    }

    private void LoadAdmin(DateTime now)
    {
        var stats = DashboardData.GetAdminStats(now);
        SetCard(lblTitle1, lblValue1, "Upcoming trips", stats.UpcomingTrips.ToString());
        SetCard(lblTitle2, lblValue2, "Tickets sold", stats.TicketsSold.ToString("N0"));
        SetCard(lblTitle3, lblValue3, "Active trains", stats.Trains.ToString());
        SetCard(lblTitle4, lblValue4, "Revenue (EGP)", stats.Revenue.ToString("N0"));
        lblList.Text = "Upcoming departures";
        dgv.Tag = "No upcoming trips. Schedule one on the Trips page.";
        bindingSource.DataSource = DashboardData.GetUpcomingDepartures(now);
        dgv.Columns["Departs"].DefaultCellStyle.Format = "ddd dd MMM  HH:mm";
        dgv.Columns["Arrives"].DefaultCellStyle.Format = "HH:mm";
    }

    private void LoadPassenger(User user, DateTime now)
    {
        var stats = DashboardData.GetPassengerStats(user.Id, now);
        nextTicket = DashboardData.GetNextTicket(user.Id, now);
        SetCard(lblTitle1, lblValue1, "My tickets", stats.MyTickets.ToString());
        SetCard(lblTitle2, lblValue2, "Upcoming journeys", stats.Upcoming.ToString());
        SetCard(lblTitle3, lblValue3, "Total spent (EGP)", stats.TotalSpent.ToString("N0"));
        SetCard(lblTitle4, lblValue4, "Next departure", nextTicket != null ? nextTicket.Departs.ToString("dd MMM HH:mm") : "—");
        lblList.Text = "Your upcoming journeys";
        dgv.Tag = "No upcoming journeys. Open Book a Ticket to find a train.";

        if (nextTicket != null)
        {
            var wait = nextTicket.Departs - now;
            string inText = wait.TotalHours >= 48 ? $"in {(int)wait.TotalDays} days"
                          : wait.TotalHours >= 1 ? $"in {(int)wait.TotalHours} h {wait.Minutes} min"
                          : $"in {Math.Max(1, wait.Minutes)} min";
            lblNextRoute.Text = $"{nextTicket.FromName}  →  {nextTicket.ToName}";
            lblNextDetail.Text = $"{nextTicket.Departs:ddd dd MMM, HH:mm}  ({inText})   ·   Train {nextTicket.TrainNumber}   ·   " +
                                 $"{nextTicket.Class} class   ·   Coach {nextTicket.Coach}, seat {nextTicket.Seat}";
            pnlNextHost.Visible = true;
        }
        bindingSource.DataSource = DashboardData.GetUpcomingTickets(user.Id, now);
        dgv.Columns["Departs"].DefaultCellStyle.Format = "ddd dd MMM  HH:mm";
    }

    private void btnNextPrint_Click(object sender, EventArgs e)
    {
        if (nextTicket != null) TicketPrinter.Preview(nextTicket, this);
    }

    static void SetCard(Label title, Label value, string titleText, string valueText)
    {
        title.Text = titleText;
        value.Text = valueText;
    }
}
