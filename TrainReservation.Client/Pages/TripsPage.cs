using System.Data;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Data;
using TrainReservation.Client.Models;
using TrainReservation.Client.UI;

namespace TrainReservation.Client.Pages;

public partial class TripsPage : UserControl
{
    private readonly BindingSource bindingSource = new BindingSource();
    private int? selectedId;
    private string selectedText = "";

    public TripsPage()
    {
        InitializeComponent();
        Theme.StyleGrid(dgv);
        Theme.StyleGrid(dgvStops, readOnly: false);
        dgv.DataSource = bindingSource;

        try
        {
            cboTrain.DisplayMember = "Display";
            cboTrain.ValueMember = "TrainId";
            cboTrain.DataSource = TrainData.GetAll();

            var filterTable = TrainData.GetAll();
            var allRow = filterTable.NewRow();
            allRow["Display"] = "All trains";
            filterTable.Rows.InsertAt(allRow, 0);
            cboFilterTrain.DisplayMember = "Display";
            cboFilterTrain.ValueMember = "TrainId";
            cboFilterTrain.DataSource = filterTable;

            colStation.DisplayMember = "Name";
            colStation.ValueMember = "StationId";
            colStation.DataSource = StationData.GetAll();
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
        }
        colStation.FlatStyle = FlatStyle.Flat;

        dtpFilter.Checked = false;
        LoadGrid();
    }

    private void LoadGrid()
    {
        DateTime? date = dtpFilter.Checked ? dtpFilter.Value.Date : null;
        int? trainId = cboFilterTrain.SelectedValue is int id ? id : null;
        try
        {
            bindingSource.DataSource = TripData.Search(date, trainId);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }

        dgv.Tag = "No trips match this filter.";
        dgv.Columns["Id"].Visible = false;
        dgv.Columns["TrainId"].Visible = false;
        dgv.Columns["Departs"].DefaultCellStyle.Format = "ddd dd/MM  HH:mm";
        dgv.Columns["Arrives"].DefaultCellStyle.Format = "ddd dd/MM  HH:mm";
        lblCount.Text = $"{bindingSource.Count} trips";
        ClearEditor();
    }

    private void Filter_Changed(object sender, EventArgs e) => LoadGrid();

    private void dgv_CellClick(object sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0) return;
        var cells = dgv.Rows[e.RowIndex].Cells;
        selectedId = (int)cells["Id"].Value;
        selectedText = $"{cells["Route"].Value} on {((DateTime)cells["Departs"].Value):dd/MM HH:mm}";
        cboTrain.SelectedValue = (int)cells["TrainId"].Value;
        dtpDeparture.Value = (DateTime)cells["Departs"].Value;

        try
        {
            var stops = TripData.GetStops(selectedId.Value);
            dgvStops.Rows.Clear();
            foreach (DataRow row in stops.Rows)
                dgvStops.Rows.Add((int)row["StationId"], row["Km"].ToString(), row["Minutes"].ToString());
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
        }
    }

    private void btnRemoveStop_Click(object sender, EventArgs e)
    {
        var row = dgvStops.CurrentRow;
        if (row != null && !row.IsNewRow) dgvStops.Rows.Remove(row);
    }

    private void dgvStops_DataError(object sender, DataGridViewDataErrorEventArgs e) => e.ThrowException = false;

    private List<StopInput> ReadStops()
    {
        dgvStops.EndEdit();
        var stops = new List<StopInput>();
        foreach (DataGridViewRow r in dgvStops.Rows)
        {
            if (r.IsNewRow) continue;
            if (r.Cells[0].Value is not int stationId)
                return Fail($"Row {r.Index + 1}: choose a station.");
            if (!int.TryParse(Convert.ToString(r.Cells[1].Value), out int km) || km < 0)
                return Fail($"Row {r.Index + 1}: km must be a whole number ≥ 0.");
            if (!int.TryParse(Convert.ToString(r.Cells[2].Value), out int min) || min < 0)
                return Fail($"Row {r.Index + 1}: minutes must be a whole number ≥ 0.");
            stops.Add(new StopInput { StationId = stationId, Km = km, Minutes = min });
        }
        if (stops.Count < 2) return Fail("A trip needs at least 2 stops.");
        if (stops[0].Km != 0 || stops[0].Minutes != 0) return Fail("The first stop must have 0 km and 0 minutes.");
        if (stops.Select(s => s.StationId).Distinct().Count() != stops.Count) return Fail("A station can appear only once in a trip.");
        for (int i = 1; i < stops.Count; i++)
            if (stops[i].Km <= stops[i - 1].Km || stops[i].Minutes <= stops[i - 1].Minutes)
                return Fail($"Stop {i + 1} must be further and later than stop {i}.");
        return stops;

        static List<StopInput> Fail(string message) { Theme.Warn(message); return null; }
    }

    private bool ReadInput(out int trainId, out List<StopInput> stops)
    {
        trainId = 0;
        stops = null;
        if (cboTrain.SelectedValue is not int id)
        {
            Theme.Warn("Choose a train.");
            return false;
        }
        trainId = id;
        if (dtpDeparture.Value < DateTime.Now)
        {
            Theme.Warn("Departure must be in the future.");
            return false;
        }
        stops = ReadStops();
        return stops != null;
    }

    private void btnAdd_Click(object sender, EventArgs e)
    {
        if (!ReadInput(out int trainId, out var stops)) return;
        try
        {
            TripData.Insert(trainId, dtpDeparture.Value, stops);
        }
        catch (BusinessException ex)
        {
            Theme.Warn(ex.Message);
            return;
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        LoadGrid();
        Theme.Info("Trip scheduled.");
    }

    private void btnUpdate_Click(object sender, EventArgs e)
    {
        if (selectedId == null)
        {
            Theme.Warn("Select a trip from the list first.");
            return;
        }
        if (!ReadInput(out int trainId, out var stops)) return;
        try
        {
            TripData.Update(selectedId.Value, trainId, dtpDeparture.Value, stops);
        }
        catch (BusinessException ex)
        {
            Theme.Warn(ex.Message);
            return;
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        LoadGrid();
        Theme.Info("Trip updated.");
    }

    private void btnDelete_Click(object sender, EventArgs e)
    {
        if (selectedId == null)
        {
            Theme.Warn("Select a trip from the list first.");
            return;
        }
        try
        {
            if (TripData.TicketCount(selectedId.Value) > 0)
            {
                Theme.Warn("This trip has booked tickets and cannot be deleted.");
                return;
            }
            if (!Theme.Confirm($"Delete trip {selectedText}?")) return;
            TripData.Delete(selectedId.Value);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        LoadGrid();
        Theme.Info("Trip deleted.");
    }

    private void btnClear_Click(object sender, EventArgs e) => ClearEditor();

    private void ClearEditor()
    {
        selectedId = null;
        selectedText = "";
        dgvStops.Rows.Clear();
        dtpDeparture.Value = DateTime.Today.AddDays(1).AddHours(8);
        dgv.ClearSelection();
    }
}
