namespace Game.Relics
{
    /// <summary>
    /// Unique identifiers for all passive Roguelike Relics (Tılsımlar).
    /// </summary>
    public enum RelicId
    {
        InkArmor = 0,         // Mürekkep Zırhı: +12 Kalkan at combat start
        SharpBrush = 1,       // Keskin Fırça: Every 3rd consecutive successful draw deals +35% damage
        IronEarth = 2,        // Demir Toprak: 土 (Toprak) grants +5 extra Kalkan
        EmberSeal = 3,        // Kor Mühür: 火 (Alev) deals +30% extra damage
        MasterSlash = 4,      // Usta Kesik: 一 (Kesik) deals +3 flat extra damage
        BloodCalligraphy = 5, // Kanlı Kaligrafi: Heal +10 HP on combat victory
        ThunderSeal = 6,      // Yıldırım Mührü: 下 (Bastır) deals +10 extra damage
        UnbreakableWill = 7,  // Sarsılmaz İrade: Below 40% HP, all attack spells deal +25% extra damage
        GoldenSeal = 8,       // Altın Mühür: +4 Kalkan on every Perfect Draw (85%+)
        CalmMind = 9,         // Sakin Zihin: Preserves Flow Combo once per combat on draw failure
        MerchantPouch = 10,   // Tüccar Kesesi: +35% Koban from Normal & Elite combat victories
        CrimsonBrush = 11     // Kızıl Fırça: Starts each combat with 10 enemy damage & Flow x1
    }
}
