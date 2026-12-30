using System.Collections.Generic;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Turkish and English texts. The other launch languages come after the prototype.</summary>
    public static class Texts
    {
        private static readonly Dictionary<string, (string tr, string en)> Table = new Dictionary<string, (string, string)>
        {
            ["goal.clear"] = ("Enkazı doğru kutulara taşı  {0}/{1}", "Move the debris to the right bins  {0}/{1}"),
            ["goal.recycle"] = ("Malzemeleri geri dönüştür", "Recycle your materials"),
            ["goal.repair"] = ("Evi onarmaya hazırsın", "You are ready to repair the house"),
            ["goal.next"] = ("Sıradaki alanı temizle", "Clear the next area"),
            ["goal.done"] = ("Ev yeniden hayat buldu!", "The house is alive again!"),
            ["goal.bakery.repair"] = ("Fırını onarmaya hazırsın", "You are ready to restore the bakery"),
            ["goal.bakery.busy"] = ("Fırın yeniden kuruluyor", "The bakery is coming back"),
            ["goal.bakery.done"] = ("Fırın yeniden açıldı!", "The bakery is open again!"),
            ["button.replay"] = ("Yeniden oyna", "Play again"),
            ["hint.drag"] = ("Parçayı aynı işaretli kutuya sürükle", "Drag the piece to the bin with the same sign"),
            ["hint.pinned"] = ("Önce üstündeki parçayı kaldır", "Lift the piece on top first"),
            ["hint.mixed"] = ("Yanlış kutu: malzemenin yarısı kayboldu", "Wrong bin: half of the material was lost"),
            ["button.recycle"] = ("Geri dönüştür", "Recycle"),
            ["button.repair"] = ("Onar", "Repair"),
            ["button.next"] = ("Göreve başla", "Start mission"),
            ["button.collect"] = ("Ödülü al", "Collect"),
            ["button.continue"] = ("Devam", "Continue"),
            ["result.title"] = ("Alan temizlendi!", "Area cleared!"),
            ["result.stars"] = ("Süre {0} sn (hedef {1})   Kayıp {2} (sınır {3})", "Time {0}s (goal {1})   Lost {2} (limit {3})"),
            ["result.reward"] = ("+{0} altın   +{1} deneyim", "+{0} gold   +{1} XP"),
            ["before"] = ("ÖNCE", "BEFORE"),
            ["after"] = ("SONRA", "AFTER"),
            ["restored"] = ("Yeniden inşa edildi!", "Rebuilt!"),
            ["level"] = ("Seviye {0}", "Level {0}"),
            ["settings"] = ("Ayarlar", "Settings"),
            ["settings.music"] = ("Müzik", "Music"),
            ["settings.effects"] = ("Efektler", "Effects"),
            ["settings.haptics"] = ("Titreşim", "Vibration"),
            ["settings.language"] = ("Dil: Türkçe", "Language: English"),
            ["on"] = ("Açık", "On"),
            ["off"] = ("Kapalı", "Off")
        };

        public static bool Turkish { get; set; } = Application.systemLanguage == SystemLanguage.Turkish;

        public static string Get(string key, params object[] values)
        {
            (string tr, string en) = Table[key];
            string text = Turkish ? tr : en;
            return values.Length == 0 ? text : string.Format(text, values);
        }
    }
}
