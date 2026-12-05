using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Data;
using TrainReservation.Client.UI;

namespace TrainReservation.Client.Pages;

public partial class TrainsPage : UserControl
{
    private readonly BindingSource bindingSource = new BindingSource();
    private int? selectedId;

    public TrainsPage()
    {
        InitializeComponent();
        Theme.StyleGrid(dgv);
        dgv.DataSource = bindingSource;
        txtNumber.DataBindings.Add("Text", bindingSource, "Number", false, DataSourceUpdateMode.Never);
        txtName.DataBindings.Add("Text", bindingSource, "Name", false, DataSourceUpdateMode.Never);
        numFirst.DataBindings.Add("Value", bindingSource, "First", true, DataSourceUpdateMode.Never);
        numSecond.DataBindings.Add("Value", bindingSource, "Second", true, DataSourceUpdateMode.Never);
        numEconomy.DataBindings.Add("Value", bindingSource, "Economy", true, DataSourceUpdateMode.Never);
        numSeats.DataBindings.Add("Value", bindingSource, "SeatsPerCoach", true, DataSourceUpdateMode.Never);
        LoadGrid();
    }

    private void LoadGrid()
    {
        string search = txtSearch.Text.Trim();
        try
        {
            bindingSource.DataSource = TrainData.Search(search);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }

        dgv.Tag = search == "" ? "No trains yet. Fill in the form and press Add." : "No trains match your search.";
        dgv.Columns["Id"].Visible = false;
        lblCount.Text = $"{bindingSource.Count} trains";
        ClearEditor();
    }

    private void txtSearch_TextChanged(object sender, EventArgs e) => LoadGrid();

    private void Capacity_Changed(object sender, EventArgs e) =>
        lblCapacity.Text = $"Total capacity: {(numFirst.Value + numSecond.Value + numEconomy.Value) * numSeats.Value} seats";

    private void dgv_CellClick(object sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0) return;
        selectedId = (int)dgv.Rows[e.RowIndex].Cells["Id"].Value;
        bindingSource.ResetCurrentItem();
        errorProvider.Clear();
    }

    private bool ValidateInput()
    {
        errorProvider.Clear();
        bool ok = true;
        string number = txtNumber.Text.Trim();

        if (!Regex.IsMatch(number, @"^\d{2,5}$"))
        {
            errorProvider.SetError(txtNumber, "2-5 digits.");
            ok = false;
        }
        else if (TrainData.NumberExists(number, selectedId))
        {
            errorProvider.SetError(txtNumber, "Number already used.");
            ok = false;
        }
        if (txtName.Text.Trim().Length < 3)
        {
            errorProvider.SetError(txtName, "Name is required (at least 3 characters).");
            ok = false;
        }
        if (numFirst.Value + numSecond.Value + numEconomy.Value == 0)
        {
            errorProvider.SetError(numEconomy, "Add at least one coach.");
            ok = false;
        }
        if (numSeats.Value % 4 != 0)
        {
            errorProvider.SetError(numSeats, "Must be a multiple of 4 (2 + 2 layout).");
            ok = false;
        }
        return ok;
    }

    private void btnAdd_Click(object sender, EventArgs e)
    {
        selectedId = null;
        try
        {
            if (!ValidateInput()) return;
            TrainData.Insert(txtNumber.Text.Trim(), txtName.Text.Trim(),
                (int)numFirst.Value, (int)numSecond.Value, (int)numEconomy.Value, (int)numSeats.Value);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        LoadGrid();
        Theme.Info("Train added.");
    }

    private void btnUpdate_Click(object sender, EventArgs e)
    {
        if (selectedId == null)
        {
            Theme.Warn("Select a train from the list first.");
            return;
        }
        try
        {
            if (!ValidateInput()) return;

            if (TrainData.HasTickets(selectedId.Value))
            {
                var layout = TrainData.GetLayout(selectedId.Value);
                if (numSeats.Value != layout.Seats || numFirst.Value < layout.First ||
                    numSecond.Value < layout.Second || numEconomy.Value < layout.Economy)
                {
                    Theme.Warn("This train has booked tickets: you can add coaches but not remove coaches or change seats per coach.");
                    return;
                }
            }

            int rows = TrainData.Update(selectedId.Value, txtNumber.Text.Trim(), txtName.Text.Trim(),
                (int)numFirst.Value, (int)numSecond.Value, (int)numEconomy.Value, (int)numSeats.Value);
            if (rows == 0)
            {
                Theme.Warn("This train no longer exists.");
                LoadGrid();
                return;
            }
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
        Theme.Info("Train updated.");
    }

    private void btnDelete_Click(object sender, EventArgs e)
    {
        if (selectedId == null)
        {
            Theme.Warn("Select a train from the list first.");
            return;
        }
        try
        {
            if (TrainData.HasTrips(selectedId.Value))
            {
                Theme.Warn("This train has scheduled trips and cannot be deleted.");
                return;
            }
            if (!Theme.Confirm($"Delete train {txtNumber.Text} - {txtName.Text}?")) return;
            TrainData.Delete(selectedId.Value);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        LoadGrid();
        Theme.Info("Train deleted.");
    }

    private void btnClear_Click(object sender, EventArgs e) => ClearEditor();

    private void ClearEditor()
    {
        selectedId = null;
        txtNumber.Clear();
        txtName.Clear();
        numFirst.Value = 0;
        numSecond.Value = 0;
        numEconomy.Value = 0;
        numSeats.Value = 40;
        errorProvider.Clear();
        dgv.ClearSelection();
    }
}
