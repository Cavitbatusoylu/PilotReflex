using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using PilotReflexChallenge.Models;

namespace PilotReflexChallenge;

public sealed record RecordRow(
    Participant Participant,
    string Time,
    string Name,
    string Best,
    string Attempts);

// Gunun kayitlarinda isim duzeltme ve kayit silme penceresi.
// Excel islemleri MainWindow uzerinden yapilir; boylece skor
// tablosu ve canli skor ekrani da hemen guncellenir.
public partial class RecordsWindow : Window
{
    private static readonly CultureInfo Turkish =
        CultureInfo.GetCultureInfo("tr-TR");

    private readonly Func<IReadOnlyList<Participant>> _source;

    // Hata varsa mesaj, basariliysa null dondurur.
    private readonly Func<Participant, string, string, string?>
        _rename;

    private readonly Func<Participant, string?> _delete;

    public RecordsWindow()
        : this(
            () => Array.Empty<Participant>(),
            (_, _, _) => null,
            _ => null)
    {
    }

    public RecordsWindow(
        Func<IReadOnlyList<Participant>> source,
        Func<Participant, string, string, string?> rename,
        Func<Participant, string?> delete)
    {
        _source = source;
        _rename = rename;
        _delete = delete;

        InitializeComponent();

        SearchInput.TextChanged += (_, _) => Refresh();

        RecordsList.SelectionChanged +=
            (_, _) => OnSelectionChanged();

        Refresh();
    }

    private Participant? Selected =>
        (RecordsList.SelectedItem as RecordRow)?.Participant;

    // Liste disaridan degistiginde (yeni kayit vb.) cagrilir.
    public void Refresh()
    {
        var selected = Selected;

        string filter = SearchInput.Text?.Trim() ?? "";

        var rows = _source()
            .Where(p => filter.Length == 0 ||
                Turkish.CompareInfo.IndexOf(
                    p.FullName, filter,
                    CompareOptions.IgnoreCase) >= 0)
            .OrderByDescending(p => p.SessionId)
            .Select(p => new RecordRow(
                p,
                p.TestDate.ToString("HH:mm"),
                p.FullName,
                p.AttemptCount > 0
                    ? $"{p.ReactionMs:F3} ms"
                    : "---",
                string.Join("   ", p.Attempts
                    .Select(a => $"{a / 1000m:F3}"))))
            .ToList();

        // Liste yenilenirken secim gecici olarak bosalir;
        // bu ara durum duzenleme kutularini temizlemesin.
        _refreshing = true;

        try
        {
            RecordsList.ItemsSource = rows;

            RecordsList.SelectedItem = rows.FirstOrDefault(
                r => ReferenceEquals(r.Participant, selected));
        }
        finally
        {
            _refreshing = false;
        }

        Title = $"Kayıtları Düzenle ({rows.Count}) - " +
                "Pilot Reflex Challenge";

        if (!ReferenceEquals(Selected, selected))
            OnSelectionChanged();
    }

    private bool _refreshing;

    private void OnSelectionChanged()
    {
        if (_refreshing)
            return;

        var participant = Selected;
        bool has = participant != null;

        EditFirstName.IsEnabled = has;
        EditLastName.IsEnabled = has;
        SaveNameButton.IsEnabled = has;
        DeleteButton.IsEnabled = has;

        ConfirmPanel.IsVisible = false;

        if (participant == null)
        {
            EditFirstName.Text = "";
            EditLastName.Text = "";
            return;
        }

        // Kullanici yazarken liste yenilenirse yazdigi kaybolmasin.
        if (!EditFirstName.IsFocused)
            EditFirstName.Text = participant.FirstName;

        if (!EditLastName.IsFocused)
            EditLastName.Text = participant.LastName;
    }

    private void SaveName_Click(
        object? sender, RoutedEventArgs e)
    {
        var participant = Selected;

        if (participant == null)
            return;

        string? error = _rename(
            participant,
            EditFirstName.Text ?? "",
            EditLastName.Text ?? "");

        if (error != null)
        {
            ShowStatus(error, true);
            return;
        }

        ShowStatus(
            $"İsim güncellendi: {participant.FullName}", false);

        // Odak kutudaysa Refresh yazilani ezmesin diye
        // guncel ismi elle yaz.
        EditFirstName.Text = participant.FirstName;
        EditLastName.Text = participant.LastName;

        Refresh();
    }

    private void Delete_Click(
        object? sender, RoutedEventArgs e)
    {
        var participant = Selected;

        if (participant == null)
            return;

        ConfirmText.Text =
            $"{participant.FullName} " +
            $"({participant.ReactionMs:F3} ms) silinsin mi?";

        ConfirmPanel.IsVisible = true;
    }

    private void ConfirmDelete_Click(
        object? sender, RoutedEventArgs e)
    {
        var participant = Selected;

        ConfirmPanel.IsVisible = false;

        if (participant == null)
            return;

        string? error = _delete(participant);

        if (error != null)
        {
            ShowStatus(error, true);
            return;
        }

        ShowStatus(
            $"Silindi: {participant.FullName} " +
            "(Excel'de 'Silinenler' sayfasında duruyor).",
            false);

        RecordsList.SelectedItem = null;

        Refresh();
    }

    private void CancelDelete_Click(
        object? sender, RoutedEventArgs e)
    {
        ConfirmPanel.IsVisible = false;
    }

    private void ShowStatus(string text, bool error)
    {
        StatusText.Text = text;

        StatusText.Foreground = error
            ? Brushes.OrangeRed
            : Brushes.LightGreen;
    }
}
