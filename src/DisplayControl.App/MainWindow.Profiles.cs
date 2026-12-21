using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DisplayControl.Core;

namespace DisplayControl.App;

public partial class MainWindow
{
    private bool _updatingPicker;
    private Profile? _editingProfile;

    private void PanelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PanelViewModel.SelectedProfile)) return;
        // A tray selection may arrive while this window is hidden.
        if (Editing && _editingProfile != null && !ReferenceEquals(_editingProfile, _panel.SelectedProfile))
            CloseEditor();
        RefreshPicker();
    }

    private void RefreshPicker()
    {
        _updatingPicker = true;
        try
        {
            bool available = _catalog.Items.Length != 0;
            var selected = _panel.SelectedProfile;
            ProfilePicker.ItemsSource = _catalog.Items;
            // Keep the edit target after a manual adjustment but allow choosing the same item again.
            ProfilePicker.SelectedItem = _panel.MatchesSelection ? selected : null;
            Placeholder.Text = selected == null ? "Selecionar perfil" : $"{selected.Name} · valores diferentes";
            Placeholder.Visibility = ProfilePicker.SelectedItem == null ? Visibility.Visible : Visibility.Collapsed;
            PickerRow.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
            ProfileHint.Visibility = available ? Visibility.Collapsed : Visibility.Visible;
            if (_catalog.Error != null) ProfileHint.Text = _catalog.Error;
            NewButton.IsEnabled = _catalog.Error == null && !Editing;
            EditButton.IsEnabled = selected != null && !Editing;
            EditButton.ToolTip = selected == null ? "Seleciona primeiro um perfil" : $"Editar «{selected.Name}»";
            ToolTipService.SetShowOnDisabled(EditButton, true);
            PickerRow.IsEnabled = !Editing;
        }
        finally { _updatingPicker = false; }
    }

    private async void ChooseProfile(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingPicker || Editing || ProfilePicker.SelectedItem is not Profile profile) return;
        if (!_panel.CanUseProfiles) { RefreshPicker(); return; }
        Placeholder.Visibility = Visibility.Collapsed;
        await _panel.ApplyProfileAsync(profile);
    }

    private void OpenEditor(Profile? profile)
    {
        _editingProfile = profile;
        _panel.Report(null);
        Editor.Visibility = Visibility.Visible;
        Confirmation.Visibility = Visibility.Collapsed;
        EditFields.Visibility = Visibility.Visible;
        EditorTitle.Text = profile == null ? "Novo perfil" : "Editar perfil";
        EditOptions.Visibility = profile == null ? Visibility.Collapsed : Visibility.Visible;
        SaveNew.Visibility = profile == null ? Visibility.Visible : Visibility.Collapsed;
        ProfileName.Text = profile?.Name ?? "";
        RefreshPicker();
        ProfileName.Focus();
        ProfileName.SelectAll();
    }

    private void NewProfile(object sender, RoutedEventArgs e) => OpenEditor(null);
    private void ManageProfiles(object sender, RoutedEventArgs e)
    {
        if (_panel.SelectedProfile is Profile profile) OpenEditor(profile);
    }

    private void CloseEditor()
    {
        _editingProfile = null;
        Editor.Visibility = Visibility.Collapsed;
        Confirmation.Visibility = Visibility.Collapsed;
        RefreshPicker();
    }

    private void CancelEditor(object sender, RoutedEventArgs e) => CloseEditor();

    private void ProfileKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Confirmation.IsVisible) return;
        e.Handled = true;
        SaveProfile(sender, e);
    }

    private void SaveProfile(object sender, RoutedEventArgs e)
    {
        if (!_panel.CanUseProfiles || Confirmation.IsVisible) return;
        try
        {
            var updated = _panel.Capture(ProfileName.Text, _editingProfile);
            Commit(updated);
        }
        catch (Exception ex) { _panel.Report(ex.Message); }
    }

    private void DeleteProfile(object sender, RoutedEventArgs e)
    {
        if (_editingProfile == null) return;
        Question.Text = $"Tem a certeza de que pretende eliminar o perfil «{_editingProfile.Name}»?";
        Confirmation.Visibility = Visibility.Visible;
        EditFields.Visibility = Visibility.Collapsed;
        CancelDelete.Focus();
    }

    private void UndoConfirmation(object sender, RoutedEventArgs e)
    {
        Confirmation.Visibility = Visibility.Collapsed;
        EditFields.Visibility = Visibility.Visible;
        ProfileName.Focus();
    }

    private void ConfirmDelete(object sender, RoutedEventArgs e)
    {
        if (_editingProfile == null || !Confirmation.IsVisible) return;
        try { Commit(null); }
        catch (Exception ex) { _panel.Report(ex.Message); }
    }

    private void Commit(Profile? result)
    {
        _catalog.Commit(_editingProfile, result);
        _editingProfile = null;
        Editor.Visibility = Confirmation.Visibility = Visibility.Collapsed;
        _panel.SetSelection(result);
        _panel.Report(result == null ? "Perfil eliminado." : $"Perfil «{result.Name}» guardado.");
    }
}
