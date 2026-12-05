using Microsoft.Data.SqlClient;
using TrainReservation.Client.Data;
using TrainReservation.Client.Models;
using TrainReservation.Client.Services;
using TrainReservation.Client.UI;

namespace TrainReservation.Client.Forms;

public partial class SeatSelectionForm : Form
{
    private readonly BookingRequest request;
    private readonly decimal fare;

    public List<TicketInfo> BookedTickets { get; } = new();

    private int Coach => cboCoach.SelectedIndex + 1;

    public SeatSelectionForm() => InitializeComponent();

    public SeatSelectionForm(BookingRequest request) : this()
    {
        this.request = request;
        fare = Fares.Calc(request.ToKm - request.FromKm, request.Class);

        lblTrip.Text = $"Train {request.TrainText}  ·  {request.Class} class";
        lblSegment.Text = $"{request.FromName}  →  {request.ToName}     " +
                          $"{request.Departs:ddd dd MMM  HH:mm} – {request.Arrives:HH:mm}     " +
                          $"{request.ToKm - request.FromKm} km";
        lblPrice.Text = $"Fare: {fare:N2} EGP";

        seatMap.SeatCount = request.SeatsPerCoach;
        for (int c = 1; c <= request.CoachCount; c++)
            cboCoach.Items.Add($"{request.Class} coach {c}");
        cboCoach.SelectedIndex = 0;

        AcceptButton = btnConfirm;
        ActiveControl = seatMap;
        Theme.Apply(this);
    }

    private void cboCoach_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (request == null || cboCoach.SelectedIndex < 0) return;

        List<int> taken;
        try
        {
            taken = TicketData.GetTakenSeats(request, Coach);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        seatMap.SetTaken(taken);
        lblFree.Text = $"{request.SeatsPerCoach - taken.Count} free seats in this coach";
        UpdateSelection();
    }

    private void seatMap_SelectedSeatChanged(object sender, EventArgs e) => UpdateSelection();

    private void UpdateSelection()
    {
        var seats = seatMap.SelectedSeats;
        btnConfirm.Enabled = seats.Count > 0;
        lblSelected.Text = seats.Count == 0 ? "No seat selected"
            : $"Coach {Coach}, seat{(seats.Count > 1 ? "s" : "")} {string.Join(", ", seats)}";
        lblPrice.Text = seats.Count > 1 ? $"Fare: {seats.Count} × {fare:N2} = {seats.Count * fare:N2} EGP" : $"Fare: {fare:N2} EGP";
    }

    private void btnConfirm_Click(object sender, EventArgs e)
    {
        var seats = seatMap.SelectedSeats.ToList();
        if (seats.Count == 0)
        {
            Theme.Warn("Please select at least one seat.");
            return;
        }
        if (!Theme.Confirm($"Book coach {Coach}, seat{(seats.Count > 1 ? "s" : "")} {string.Join(", ", seats)} " +
                           $"for {seats.Count * fare:N2} EGP?")) return;

        try
        {
            var ids = TicketData.BookSeats(request, Coach, seats, Session.CurrentUser.Id);
            BookedTickets.AddRange(TicketData.GetByIds(ids));
        }
        catch (BusinessException ex)
        {
            Theme.Warn(ex.Message);
            cboCoach_SelectedIndexChanged(sender, e);
            return;
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
