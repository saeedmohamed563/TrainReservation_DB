using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Data;
using TrainReservation.Client.UI;

namespace TrainReservation.Client.Pages;

public partial class StationsPage : UserControl
{
    private readonly BindingSource bindingSource = new BindingSource();
    private int? selectedId;

    public StationsPage()
    {
        InitializeComponent();
        Theme.StyleGrid(dgv);
        dgv.DataSource = bindingSource;
        txtCode.DataBindings.Add("Text", bindingSource, "Code", false, DataSourceUpdateMode.Never);
        txtName.DataBindings.Add("Text", bindingSource, "Name", false, DataSourceUpdateMode.Never);
        txtCity.DataBindings.Add("Text", bindingSource, "City", false, DataSourceUpdateMode.Never);
        LoadGrid();
    }

    private void LoadGrid()
    {
        string search = txtSearch.Text.Trim();
        try
        {
            bindingSource.DataSource = StationData.Search(search);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }

        dgv.Tag = search == "" ? "No stations yet. Fill in the form and press Add." : "No stations match your search.";
        dgv.Columns["Id"].Visible = false;
        lblCount.Text = $"{bindingSource.Count} stations";
        ClearEditor();
    }

    private void txtSearch_TextChanged(object sender, EventArgs e) => LoadGrid();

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
        string code = txtCode.Text.Trim();

        if (!Regex.IsMatch(code, "^[A-Z]{3}$"))
        {
            errorProvider.SetError(txtCode, "Exactly 3 capital letters.");
            ok = false;
        }
        else if (StationData.CodeExists(code, selectedId))
        {
            errorProvider.SetError(txtCode, "Code already used.");
            ok = false;
        }
        if (txtName.Text.Trim().Length < 2)
        {
            errorProvider.SetError(txtName, "Name is required.");
            ok = false;
        }
        if (txtCity.Text.Trim().Length < 2)
        {
            errorProvider.SetError(txtCity, "City is required.");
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
            StationData.Insert(txtCode.Text.Trim(), txtName.Text.Trim(), txtCity.Text.Trim());
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        LoadGrid();
        Theme.Info("Station added.");
    }

    private void btnUpdate_Click(object sender, EventArgs e)
    {
        if (selectedId == null)
        {
            Theme.Warn("Select a station from the list first.");
            return;
        }
        try
        {
            if (!ValidateInput()) return;
            int rows = StationData.Update(selectedId.Value, txtCode.Text.Trim(), txtName.Text.Trim(), txtCity.Text.Trim());
            if (rows == 0)
            {
                Theme.Warn("This station no longer exists.");
                LoadGrid();
                return;
            }
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        LoadGrid();
        Theme.Info("Station updated.");
    }

    private void btnDelete_Click(object sender, EventArgs e)
    {
        if (selectedId == null)
        {
            Theme.Warn("Select a station from the list first.");
            return;
        }
        try
        {
            if (StationData.IsUsedByTrips(selectedId.Value))
            {
                Theme.Warn("This station is used by scheduled trips and cannot be deleted.");
                return;
            }
            if (!Theme.Confirm($"Delete station '{txtName.Text}'?")) return;
            StationData.Delete(selectedId.Value);
        }
        catch (SqlException ex)
        {
            Theme.Error(Db.GetMessage(ex));
            return;
        }
        LoadGrid();
        Theme.Info("Station deleted.");
    }

    private void btnClear_Click(object sender, EventArgs e) => ClearEditor();

    private void ClearEditor()
    {
        selectedId = null;
        txtCode.Clear();
        txtName.Clear();
        txtCity.Clear();
        errorProvider.Clear();
        dgv.ClearSelection();
    }
}
