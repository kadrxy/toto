using System.Text.Json;

namespace TrialsOverlay.Core.Tests;

// The Notlar page's texts (spec goal 8, G7): the tab, the three page names, the two roadmap states and the empty line, in all ten
// locale files exactly as specified; the compiled English is the en-US value. The offline line reuses AccessOffline.
public class NotesTextTests
{
    static readonly string[] Ids = { "tr-TR", "ar-SA", "de-DE", "en-US", "es-ES", "fr-FR", "it-IT", "pl-PL", "ru-RU", "zh-CN" };

    // G7, one row per key, the values in the order of Ids.
    static readonly (string Key, string[] Values)[] Specified =
    {
        ("TabNotes", new[] { "Yenilikler", "ما الجديد", "Neuigkeiten", "What's new", "Novedades", "Nouveautés", "Novità", "Co nowego", "Что нового", "最新动态" }),
        ("NotesUpdates", new[] { "Güncellemeler", "التحديثات", "Updates", "Updates", "Actualizaciones", "Mises à jour", "Aggiornamenti", "Aktualizacje", "Обновления", "更新" }),
        ("NotesRoadmap", new[] { "Yakında", "قريبًا", "Demnächst", "Coming soon", "Próximamente", "Bientôt", "In arrivo", "Wkrótce", "Скоро", "即将推出" }),
        ("NotesMurkoff", new[] { "Murkoff notları", "ملاحظات Murkoff", "Murkoff-Notizen", "Murkoff notes", "Notas de Murkoff", "Notes Murkoff", "Note Murkoff", "Notatki Murkoff", "Заметки Murkoff", "Murkoff 笔记" }),
        ("RoadmapPlanned", new[] { "Planlandı", "مخطط له", "Geplant", "Planned", "Planeado", "Prévu", "Pianificato", "Zaplanowane", "Запланировано", "已计划" }),
        ("RoadmapDoing", new[] { "Yapılıyor", "قيد العمل", "In Arbeit", "In progress", "En curso", "En cours", "In corso", "W toku", "В работе", "进行中" }),
        ("NotesEmpty", new[] { "Burada henüz bir şey yok.", "لا يوجد شيء هنا بعد.", "Hier ist noch nichts.", "Nothing here yet.", "Aún no hay nada aquí.", "Rien ici pour le moment.", "Ancora niente qui.", "Na razie nic tu nie ma.", "Здесь пока ничего нет.", "这里还没有内容。" }),
    };

    [Fact] public void NotesTexts_AsSpecified()
    {
        Assert.Equal(Locales.All.OrderBy(id => id, StringComparer.Ordinal), Ids.OrderBy(id => id, StringComparer.Ordinal));
        for (var i = 0; i < Ids.Length; i++)
        {
            var data = TestLanguage.Load(Ids[i]);
            Assert.NotNull(data);
            foreach (var (key, values) in Specified)
            {
                Assert.True(data!.App.TryGetValue(key, out var value), Ids[i] + " has no " + key);
                Assert.Equal(values[i], value);
            }
        }
        foreach (var (key, values) in Specified)
            Assert.Equal(values[Array.IndexOf(Ids, Locales.English)], EnglishText.All[key]);
        // Through WindowText in the tests' Turkish.
        Assert.Equal("Yenilikler", WindowText.TabNotes);
        Assert.Equal(new[] { "Güncellemeler", "Yakında", "Murkoff notları", "Planlandı", "Yapılıyor", "Burada henüz bir şey yok." },
            new[] { WindowText.NotesUpdates, WindowText.NotesRoadmap, WindowText.NotesMurkoff, WindowText.RoadmapPlanned, WindowText.RoadmapDoing, WindowText.NotesEmpty });
    }

    // G9: TabNotes right after TabSettings, the six page texts right after NotesDisclaimer, in every file and in the compiled English.
    [Fact] public void NotesTexts_SitWhereSpecified()
    {
        var pageKeys = new[] { "NotesDisclaimer", "NotesUpdates", "NotesRoadmap", "NotesMurkoff", "RoadmapPlanned", "RoadmapDoing", "NotesEmpty" };
        foreach (var id in Ids)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestLanguage.LocalesFolder, id + ".json")));
            var keys = doc.RootElement.GetProperty("app").EnumerateObject().Select(p => p.Name).ToList();
            Assert.Equal(keys.IndexOf("TabSettings") + 1, keys.IndexOf("TabNotes"));
            var start = keys.IndexOf("NotesDisclaimer");
            Assert.Equal(pageKeys, keys.Skip(start).Take(pageKeys.Length));
        }
        var compiled = EnglishText.All.Keys.ToList();
        Assert.Equal(compiled.IndexOf("TabSettings") + 1, compiled.IndexOf("TabNotes"));
        Assert.Equal(pageKeys, compiled.Skip(compiled.IndexOf("NotesDisclaimer")).Take(pageKeys.Length));
    }
}
