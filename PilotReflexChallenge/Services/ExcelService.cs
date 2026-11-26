using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using ClosedXML.Excel;
using PilotReflexChallenge.Models;

namespace PilotReflexChallenge.Services;

public sealed class ExcelService
{
    public string FilePath { get; }

    public string Folder { get; }

    // Son Load() cagrisinda okunamayip atlanan satir sayisi.
    public int SkippedRows { get; private set; }

    public ExcelService()
    {
        Folder = PlatformHelper.DataFolder;

        Directory.CreateDirectory(Folder);

        FilePath = Path.Combine(Folder,
            $"Reflex_{DateTime.Now:yyyy-MM-dd}.xlsx");
    }

    // Dosya hic acilamiyorsa (bozuk/yarim kalmis) silinmez;
    // yedek adiyla kenara alinir ki yeni kayitlar temiz bir
    // dosyaya yazilabilsin. Yedek dosyanin yolunu dondurur.
    public string QuarantineFile()
    {
        string backup = Path.Combine(Folder,
            Path.GetFileNameWithoutExtension(FilePath) +
            $".bozuk-{DateTime.Now:HHmmss}.xlsx");

        File.Move(FilePath, backup);

        return backup;
    }

    public void Save(Participant participant)
    {
        if (!participant.IsCompleted)
            throw new InvalidOperationException(
                "Üç geçerli deneme tamamlanmadı.");

        using var workbook = File.Exists(FilePath)
            ? OpenWorkbook()
            : new XLWorkbook();

        var sheet = workbook.Worksheets
            .FirstOrDefault(x => x.Name == "Sonuclar")
            ?? workbook.Worksheets.Add("Sonuclar");

        string[] headers =
        {
            "Oturum ID", "Ad", "Soyad",
            "En Iyi Sure (us)", "En Iyi Sure (ms)",
            "En Iyi Skor Tarihi",
            "Deneme 1 (ms)", "Deneme 2 (ms)",
            "Deneme 3 (ms)"
        };

        for (int i = 0; i < headers.Length; i++)
            sheet.Cell(1, i + 1).Value = headers[i];

        sheet.Range("A1:I1").Style.Font.Bold = true;
        sheet.Range("A1:I1").Style.Fill.BackgroundColor =
            XLColor.DarkBlue;

        sheet.Range("A1:I1").Style.Font.FontColor =
            XLColor.White;

        sheet.SheetView.FreezeRows(1);

        // Tekrar kaydetme halinde ayni oturumu cogaltma.
        var existing = FindRow(sheet, participant.SessionId);

        int row = existing?.RowNumber()
            ?? (sheet.LastRowUsed()?.RowNumber() ?? 1) + 1;

        sheet.Cell(row, 1).Value = participant.SessionId;
        sheet.Cell(row, 2).Value = participant.FirstName;
        sheet.Cell(row, 3).Value = participant.LastName;
        sheet.Cell(row, 4).Value = participant.ReactionUs;
        sheet.Cell(row, 5).Value = participant.ReactionMs;
        sheet.Cell(row, 6).Value = participant.TestDate;

        for (int i = 0; i < 3; i++)
        {
            sheet.Cell(row, 7 + i).Value =
                participant.Attempts[i] / 1000m;
        }

        sheet.Cell(row, 5).Style.NumberFormat.Format =
            "0.000";

        sheet.Range(row, 7, row, 9)
            .Style.NumberFormat.Format = "0.000";

        sheet.Cell(row, 6).Style.DateFormat.Format =
            "dd.MM.yyyy HH:mm:ss";

        sheet.Columns().AdjustToContents();

        SaveWorkbook(workbook);
    }

    // ========================================
    // KAYIT DUZELTME / SILME
    // ========================================

    public void UpdateName(
        uint sessionId, string firstName, string lastName)
    {
        using var workbook = OpenWorkbook();

        var sheet = GetResultsSheet(workbook);

        var row = FindRow(sheet, sessionId)
            ?? throw new InvalidOperationException(
                "Kayıt Excel dosyasında bulunamadı.");

        row.Cell(2).Value = firstName;
        row.Cell(3).Value = lastName;

        sheet.Columns().AdjustToContents();

        SaveWorkbook(workbook);
    }

    // Kayit tamamen silinmez; ayni dosyada "Silinenler"
    // sayfasina silinme tarihiyle birlikte tasinir.
    public void Delete(uint sessionId)
    {
        using var workbook = OpenWorkbook();

        var sheet = GetResultsSheet(workbook);

        var row = FindRow(sheet, sessionId)
            ?? throw new InvalidOperationException(
                "Kayıt Excel dosyasında bulunamadı.");

        var trash = workbook.Worksheets
            .FirstOrDefault(x => x.Name == DeletedSheet);

        if (trash == null)
        {
            trash = workbook.Worksheets.Add(DeletedSheet);

            sheet.Range(1, 1, 1, 9).CopyTo(trash.Cell(1, 1));

            trash.Cell(1, 10).Value = "Silinme Tarihi";
            trash.Cell(1, 10).Style = sheet.Cell(1, 9).Style;
            trash.SheetView.FreezeRows(1);
        }

        int target =
            (trash.LastRowUsed()?.RowNumber() ?? 1) + 1;

        sheet.Range(row.RowNumber(), 1, row.RowNumber(), 9)
            .CopyTo(trash.Cell(target, 1));

        trash.Cell(target, 10).Value = DateTime.Now;
        trash.Cell(target, 10).Style.DateFormat.Format =
            "dd.MM.yyyy HH:mm:ss";

        trash.Columns().AdjustToContents();

        row.Delete();

        SaveWorkbook(workbook);
    }

    private const string DeletedSheet = "Silinenler";

    private static IXLWorksheet GetResultsSheet(
        XLWorkbook workbook)
    {
        return workbook.Worksheets
                   .FirstOrDefault(x => x.Name == "Sonuclar")
               ?? throw new InvalidOperationException(
                   "Excel'de 'Sonuclar' sayfası bulunamadı.");
    }

    private static IXLRow? FindRow(
        IXLWorksheet sheet, uint sessionId)
    {
        return sheet.RowsUsed().Skip(1)
            .FirstOrDefault(r =>
                r.Cell(1).TryGetValue<uint>(out uint id)
                && id == sessionId);
    }

    // Once gecici dosyaya yazilir, sonra tek hamlede yer
    // degistirilir; yarim kalan kayit dosyayi bozmaz.
    private void SaveWorkbook(XLWorkbook workbook)
    {
        string tempPath = FilePath + ".tmp.xlsx";

        try
        {
            workbook.SaveAs(tempPath);
            File.Move(tempPath, FilePath, true);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    public List<Participant> Load()
    {
        var participants = new List<Participant>();

        SkippedRows = 0;

        if (!File.Exists(FilePath))
            return participants;

        using var workbook = OpenWorkbook();

        // Sayfa elle silinmis/yeniden adlandirilmissa bos baslanir;
        // Save() ayni dosyaya yeni "Sonuclar" sayfasi ekler.
        var sheet = workbook.Worksheets
            .FirstOrDefault(x => x.Name == "Sonuclar");

        if (sheet == null)
            return participants;

        foreach (var row in sheet.RowsUsed().Skip(1))
        {
            // Elle duzenlenmis/bozuk satir tum listeyi dusurmesin.
            if (!row.Cell(1).TryGetValue<uint>(out uint id) ||
                !row.Cell(4).TryGetValue<uint>(out uint us) ||
                !row.Cell(6).TryGetValue<DateTime>(out var date))
            {
                SkippedRows++;
                continue;
            }

            var participant = new Participant
            {
                SessionId = id,
                FirstName = row.Cell(2).GetString(),
                LastName = row.Cell(3).GetString(),
                ReactionUs = us,
                TestDate = date
            };

            for (int i = 7; i <= 9; i++)
            {
                if (row.Cell(i).TryGetValue<decimal>(
                    out decimal ms) && !row.Cell(i).IsEmpty())
                {
                    participant.Attempts.Add(
                        (uint)(ms * 1000m));
                }
            }

            participants.Add(participant);
        }

        return participants;
    }

    // Windows'ta Excel acik dosyayi kilitler. Dosya paylasimli
    // modda bellege alinir; boylece Excel'de acikken de okunabilir
    // ve kendi tutamacimiz kayit sirasinda dosyayi kilitlemez.
    private XLWorkbook OpenWorkbook()
    {
        var memory = new MemoryStream();

        using (var file = new FileStream(
            FilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete))
        {
            file.CopyTo(memory);
        }

        memory.Position = 0;

        return new XLWorkbook(memory);
    }
}