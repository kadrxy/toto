namespace TrialsOverlay.Core.Tests;

// The texts of the note field and the Not defteri page, in all ten languages.
public sealed class NotebookTextTests
{
    static readonly string[] Ids = { "tr-TR", "ar-SA", "de-DE", "en-US", "es-ES", "fr-FR", "it-IT", "pl-PL", "ru-RU", "zh-CN" };

    // One row per key, the values in the order of Ids.
    static readonly (string Key, string[] Values)[] Specified =
    {
        ("TabNotebook", new[] { "Not defteri", "دفتر الملاحظات", "Notizbuch", "Notebook", "Cuaderno", "Carnet de notes", "Taccuino", "Notatnik", "Блокнот", "笔记本" }),
        ("YourNote", new[] { "Notun", "ملاحظتك", "Deine Notiz", "Your note", "Tu nota", "Ta note", "La tua nota", "Twoja notatka", "Ваша заметка", "你的笔记" }),
        ("NoteHint", new[] { "Bu imtihan için not al…", "اكتب ملاحظة لهذه التجربة…", "Schreib eine Notiz zu diesem Trial…", "Write a note for this trial…", "Escribe una nota para este trial…", "Écris une note pour cette épreuve…", "Scrivi una nota per questo test…", "Napisz notatkę do tej próby…", "Заметка к этому испытанию…", "为这场试炼写点笔记…" }),
        ("NoteSaved", new[] { "Kaydedildi", "تم الحفظ", "Gespeichert", "Saved", "Guardado", "Enregistré", "Salvato", "Zapisano", "Сохранено", "已保存" }),
        ("NoNote", new[] { "Not yok", "لا توجد ملاحظة", "Keine Notiz", "No note", "Sin nota", "Aucune note", "Nessuna nota", "Brak notatki", "Нет заметки", "没有笔记" }),
        // The one file these speak of is the notes': a "save file" would be read as the game's.
        ("TooManyToSave", new[] { "Notların 4 MiB sınırını aşıyor", "ملاحظاتك تتجاوز حد 4 MiB", "Deine Notizen überschreiten das Limit von 4 MiB", "Your notes are over the 4 MiB limit", "Tus notas superan el límite de 4 MiB", "Tes notes dépassent la limite de 4 Mio", "Le tue note superano il limite di 4 MiB", "Twoje notatki przekraczają limit 4 MiB", "Ваши заметки превышают лимит в 4 МиБ", "你的笔记超过 4 MiB 的上限" }),
        ("DataLocked", new[] { "Notların okunamadı; değişiklikler kaydedilmiyor. Uygulamayı yeniden başlat.", "تعذّرت قراءة ملاحظاتك؛ لا تُحفظ التغييرات. أعد تشغيل التطبيق.", "Deine Notizen konnten nicht gelesen werden; Änderungen werden nicht gespeichert. Starte die App neu.", "Your notes could not be read; changes are not being saved. Restart the app.", "No se pudieron leer tus notas; los cambios no se están guardando. Reinicia la aplicación.", "Impossible de lire tes notes ; les modifications ne sont pas enregistrées. Redémarre l'application.", "Impossibile leggere le tue note; le modifiche non vengono salvate. Riavvia l'app.", "Nie udało się odczytać twoich notatek; zmiany nie są zapisywane. Uruchom aplikację ponownie.", "Не удалось прочитать ваши заметки; изменения не сохраняются. Перезапустите приложение.", "无法读取你的笔记；更改不会被保存。请重新启动应用。" }),
        ("BrokenFile", new[] { "Notların okunamadı; dosya {fileName} adıyla saklandı.", "تعذّرت قراءة ملاحظاتك؛ تم الاحتفاظ بالملف باسم {fileName}.", "Deine Notizen konnten nicht gelesen werden; die Datei wurde als {fileName} aufbewahrt.", "Your notes could not be read; the file was kept as {fileName}.", "No se pudieron leer tus notas; el archivo se conservó como {fileName}.", "Impossible de lire tes notes ; le fichier a été conservé sous le nom {fileName}.", "Impossibile leggere le tue note; il file è stato conservato come {fileName}.", "Nie udało się odczytać twoich notatek; plik zachowano jako {fileName}.", "Не удалось прочитать ваши заметки; файл сохранён как {fileName}.", "无法读取你的笔记；文件已另存为 {fileName}。" }),
        ("NoteTrialUnfit", new[] { "Bu imtihan için not saklanamıyor.", "لا يمكن حفظ ملاحظة لهذه التجربة.", "Für dieses Trial kann keine Notiz gespeichert werden.", "No note can be kept for this trial.", "No se puede guardar una nota para este trial.", "Aucune note ne peut être enregistrée pour cette épreuve.", "Non è possibile salvare una nota per questo test.", "Dla tej próby nie można zapisać notatki.", "Для этого испытания нельзя сохранить заметку.", "无法为这场试炼保存笔记。" }),
    };

    [Fact] public void Texts_AsSpecified()
    {
        Assert.Equal(Locales.All.OrderBy(id => id, StringComparer.Ordinal), Ids.OrderBy(id => id, StringComparer.Ordinal));
        for (var i = 0; i < Ids.Length; i++)
        {
            var data = TestLanguage.Load(Ids[i]);
            Assert.NotNull(data);
            foreach (var (key, values) in Specified) Assert.Equal((Ids[i], key, values[i]), (Ids[i], key, data!.App.GetValueOrDefault(key)));
        }
        foreach (var (key, values) in Specified)
            Assert.Equal(values[Array.IndexOf(Ids, Locales.English)], EnglishText.All[key]);
        // Through WindowText in the tests' Turkish.
        Assert.Equal(Specified.Select(s => s.Values[0]),
            new[]
            {
                WindowText.TabNotebook, WindowText.YourNote, WindowText.NoteHint, WindowText.NoteSaved, WindowText.NoNote, WindowText.TooManyToSave, WindowText.DataLocked,
                WindowText.BrokenFile("{fileName}"), WindowText.NoteTrialUnfit,
            });
    }

    // The two rail pages about notes are told apart in every language: the player's own, and what is new in the app.
    [Fact] public void TheTwoPagesNames_Differ()
    {
        foreach (var id in Ids)
        {
            var app = TestLanguage.Load(id)!.App;
            Assert.NotEqual(app["TabNotes"], app["TabNotebook"]);
        }
    }

    [Fact] public void NoteCount_InTheLanguagesGrouping()
    {
        Assert.Equal("3.812 / 4.000", WindowText.NoteCount(3812));
        Assert.Equal("4.000 / 4.000", WindowText.NoteCount(NoteBook.MaxLength));
    }
}
