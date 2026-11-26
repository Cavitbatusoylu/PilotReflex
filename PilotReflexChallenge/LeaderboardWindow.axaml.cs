using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using PilotReflexChallenge.Models;

namespace PilotReflexChallenge;

// Skor ekraninda gosterilecek son yarismaci bilgisi.
// TopIndex: ilk 10 icindeki yeri (0 tabanli), degilse -1.
public sealed record LatestResult(
    Participant Participant,
    int Rank,
    int Total,
    int TopIndex);

public sealed record RankRow(
    string Text,
    IBrush Background,
    IBrush Border);

public partial class LeaderboardWindow : Window
{
    private static readonly IBrush CardBrush =
        new SolidColorBrush(Color.Parse("#172236"));

    private static readonly IBrush HighlightBrush =
        new SolidColorBrush(Color.Parse("#0C4A6E"));

    private static readonly IBrush AccentBrush =
        new SolidColorBrush(Color.Parse("#38BDF8"));

    private static readonly IBrush GoldBrush =
        new SolidColorBrush(Color.Parse("#FBBF24"));

    private const int RecordDisplaySeconds = 6;

    private readonly DispatcherTimer _recordTimer;

    public LeaderboardWindow()
    {
        InitializeComponent();

        KeyDown += OnKeyDown;

        _recordTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(RecordDisplaySeconds)
        };

        _recordTimer.Tick += (_, _) =>
        {
            _recordTimer.Stop();
            HideRecord();
        };

        Closed += (_, _) => _recordTimer.Stop();
    }

    // ========================================
    // SKORLAR
    // ========================================

    public void UpdateScores(
        IReadOnlyList<Participant> participants,
        LatestResult? latest)
    {
        int highlight = latest?.TopIndex ?? -1;

        ShowPodium(
            participants.ElementAtOrDefault(0),
            FirstName,
            FirstScore);

        ShowPodium(
            participants.ElementAtOrDefault(1),
            SecondName,
            SecondScore);

        ShowPodium(
            participants.ElementAtOrDefault(2),
            ThirdName,
            ThirdScore);

        HighlightCard(FirstCard, highlight == 0,
            GoldBrush, 2);

        HighlightCard(SecondCard, highlight == 1,
            null, 0);

        HighlightCard(ThirdCard, highlight == 2,
            null, 0);

        RankingList.ItemsSource = Enumerable.Range(3, 7)
            .Select(i =>
            {
                var participant =
                    participants.ElementAtOrDefault(i);

                string text = participant == null
                    ? $"{i + 1:00}.   ---"
                    : $"{i + 1:00}.   " +
                      $"{DisplayName(participant)} — " +
                      $"{participant.ReactionMs:F3} ms";

                bool isLatest = i == highlight;

                return new RankRow(
                    text,
                    isLatest ? HighlightBrush : CardBrush,
                    isLatest ? AccentBrush : Brushes.Transparent);
            })
            .ToList();

        ShowLatest(latest);
    }

    private void ShowLatest(LatestResult? latest)
    {
        LatestCard.IsVisible = latest != null;

        if (latest == null)
            return;

        LatestName.Text = DisplayName(latest.Participant);

        LatestScore.Text =
            $"{latest.Participant.ReactionMs:F3} ms";

        LatestRank.Text =
            $"{latest.Rank}. sıra / {latest.Total}";
    }

    private static void HighlightCard(
        Border card,
        bool highlighted,
        IBrush? normalBorder,
        double normalThickness)
    {
        card.BorderBrush = highlighted
            ? AccentBrush
            : normalBorder;

        card.BorderThickness = new Thickness(
            highlighted ? 3 : normalThickness);
    }

    private static void ShowPodium(
        Participant? participant,
        TextBlock name,
        TextBlock score)
    {
        name.Text = participant == null
            ? "---"
            : DisplayName(participant);

        score.Text = participant == null
            ? "--- ms"
            : $"{participant.ReactionMs:F3} ms";
    }

    public static string DisplayName(
        Participant participant)
    {
        return string.IsNullOrWhiteSpace(
            participant.LastName)
                ? participant.FirstName
                : $"{participant.FirstName} " +
                  $"{participant.LastName[0]}.";
    }

    // ========================================
    // LOGO VE QR KOD
    // ========================================

    public void ApplyBranding(
        Bitmap? logo,
        Bitmap? qr,
        string? caption)
    {
        LogoImage.Source = logo;
        LogoImage.IsVisible = logo != null;

        QrImage.Source = qr;
        QrCaption.Text = caption ?? "";
        QrCaption.IsVisible =
            !string.IsNullOrWhiteSpace(caption);
        QrPanel.IsVisible = qr != null;
    }

    // ========================================
    // YENI REKOR KUTLAMASI
    // ========================================

    public void ShowNewRecord(
        Participant participant,
        Participant? previous)
    {
        RecordName.Text = DisplayName(participant);

        RecordScore.Text =
            $"{participant.ReactionMs:F3} ms";

        RecordPrevious.Text = previous == null
            ? ""
            : $"Önceki rekor: {DisplayName(previous)} — " +
              $"{previous.ReactionMs:F3} ms";

        IsRecordVisible = true;

        RecordOverlay.Opacity = 1;

        RecordContent.RenderTransform =
            TransformOperations.Parse("scale(1)");

        _recordTimer.Stop();
        _recordTimer.Start();
    }

    // Kutlama ekranda mi? (Opacity animasyon sirasinda ara
    // degerler aldigi icin ayri durum tutulur.)
    public bool IsRecordVisible { get; private set; }

    private void HideRecord()
    {
        IsRecordVisible = false;

        RecordOverlay.Opacity = 0;

        RecordContent.RenderTransform =
            TransformOperations.Parse("scale(0.6)");
    }

    // ========================================
    // KLAVYE
    // ========================================

    private void OnKeyDown(
        object? sender,
        KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            WindowState =
                WindowState == WindowState.FullScreen
                    ? WindowState.Normal
                    : WindowState.FullScreen;

            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            // Kutlama aciksa once onu kapat.
            if (IsRecordVisible)
            {
                _recordTimer.Stop();
                HideRecord();
            }
            else
            {
                WindowState = WindowState.Normal;
            }

            e.Handled = true;
        }
    }
}
