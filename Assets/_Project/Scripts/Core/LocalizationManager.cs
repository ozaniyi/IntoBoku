using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Relics;
using UnityEngine;

namespace Game.Core
{
    public enum AppLanguage
    {
        Turkish,
        English
    }

    /// <summary>
    /// Lightweight, zero-dependency, IL2CPP-friendly TR / EN localization manager.
    /// Auto-detects Turkish on first launch if Application.systemLanguage == Turkish, otherwise English.
    /// Operates strictly at the display layer so internal IDs and PlayerPrefs progression are never affected.
    /// </summary>
    public static class LocalizationManager
    {
        public const string LanguagePrefKey = "IntoBoku_Language";

        public static event Action OnLanguageChanged;

        private static bool _initialized;
        private static AppLanguage _currentLanguage = AppLanguage.Turkish;

        public static AppLanguage CurrentLanguage
        {
            get
            {
                EnsureInitialized();
                return _currentLanguage;
            }
        }

        public static bool IsEnglish => CurrentLanguage == AppLanguage.English;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            if (PlayerPrefs.HasKey(LanguagePrefKey))
            {
                string saved = PlayerPrefs.GetString(LanguagePrefKey, "tr");
                _currentLanguage = string.Equals(saved, "en", StringComparison.OrdinalIgnoreCase)
                    ? AppLanguage.English
                    : AppLanguage.Turkish;
            }
            else
            {
                _currentLanguage = Application.systemLanguage == SystemLanguage.Turkish
                    ? AppLanguage.Turkish
                    : AppLanguage.English;
            }
        }

        public static void SetLanguage(AppLanguage language)
        {
            EnsureInitialized();
            if (_currentLanguage == language) return;

            _currentLanguage = language;
            PlayerPrefs.SetString(LanguagePrefKey, language == AppLanguage.English ? "en" : "tr");
            PlayerPrefs.Save();
            OnLanguageChanged?.Invoke();
        }

        public static void ToggleLanguage()
        {
            SetLanguage(IsEnglish ? AppLanguage.Turkish : AppLanguage.English);
        }

        public static string Get(string key)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(key)) return string.Empty;

            if (Table.TryGetValue(key, out Entry entry))
            {
                return _currentLanguage == AppLanguage.English ? entry.En : entry.Tr;
            }

            return key;
        }

        public static string Format(string key, params object[] args)
        {
            string template = Get(key);
            if (args == null || args.Length == 0) return template;
            try
            {
                return string.Format(template, args);
            }
            catch
            {
                return template;
            }
        }

        // === Display-Only Entity Helpers (Never mutates ScriptableObject assets or internal IDs) ===

        public static string GetSpellName(SpellData spell)
        {
            if (spell == null) return string.Empty;
            if (!IsEnglish) return spell.displayName;

            switch (spell.spellId)
            {
                case "kesik": return "Slash";
                case "toprak": return "Earth";
                case "bastir": return "Suppress";
                case "alev": return "Flame";
                case "zehir": return "Venom";
                case "sifa": return "Heal";
                case "infaz": return "Execute";
            }

            switch (spell.spellType)
            {
                case SpellType.Attack: return spell.damage >= 25 ? "Flame" : "Slash";
                case SpellType.Shield: return "Earth";
                case SpellType.Stun: return "Suppress";
                case SpellType.Poison: return "Venom";
                case SpellType.Heal: return "Heal";
                case SpellType.Execute: return "Execute";
                default: return spell.displayName;
            }
        }

        public static string GetSpellShortEffect(SpellData spell)
        {
            if (spell == null) return string.Empty;
            switch (spell.spellType)
            {
                case SpellType.Attack:
                    return Format("spell_desc_attack", spell.damage);
                case SpellType.Shield:
                    return Format("spell_desc_shield", Mathf.Max(1, spell.shieldAmount));
                case SpellType.Stun:
                    return Format("spell_desc_stun", spell.damage, Mathf.RoundToInt(spell.stunPushbackPercent * 100f));
                case SpellType.Poison:
                    return Format("spell_desc_poison", spell.damage, spell.dotDamagePerTick, Mathf.RoundToInt(spell.dotDurationSeconds));
                case SpellType.Heal:
                    return Format("spell_desc_heal", spell.healAmount);
                case SpellType.Execute:
                    return Format("spell_desc_execute", spell.damage, spell.damage + spell.executeBonusDamage, Mathf.RoundToInt(spell.executeHpThreshold * 100f));
                default:
                    return string.Empty;
            }
        }

        public static string GetEnemyName(EnemyData enemy)
        {
            if (enemy == null) return Get("enemy_default");
            if (!IsEnglish) return enemy.enemyName;

            string raw = enemy.enemyName ?? string.Empty;
            if (raw.IndexOf("Gölgesi", StringComparison.OrdinalIgnoreCase) >= 0) return "Ink Shade";
            if (raw.IndexOf("Shinobi", StringComparison.OrdinalIgnoreCase) >= 0) return "Shadow Shinobi";
            if (raw.IndexOf("Keşiş", StringComparison.OrdinalIgnoreCase) >= 0) return "Iron Monk";
            if (raw.IndexOf("Samuray", StringComparison.OrdinalIgnoreCase) >= 0) return "Armored Samurai";
            if (raw.IndexOf("Rahip", StringComparison.OrdinalIgnoreCase) >= 0) return "Shadow Priest";
            if (raw.IndexOf("Oni", StringComparison.OrdinalIgnoreCase) >= 0) return "Crimson Oni";
            if (raw.IndexOf("Şogun", StringComparison.OrdinalIgnoreCase) >= 0) return "Dark Shogun";
            return raw;
        }

        public static string GetRelicName(RelicData relic)
        {
            if (relic == null) return string.Empty;
            if (!IsEnglish) return relic.displayName;

            switch (relic.id)
            {
                case RelicId.InkArmor: return "Ink Armor";
                case RelicId.SharpBrush: return "Sharp Brush";
                case RelicId.IronEarth: return "Iron Earth";
                case RelicId.EmberSeal: return "Ember Seal";
                case RelicId.MasterSlash: return "Master Slash";
                case RelicId.BloodCalligraphy: return "Blood Calligraphy";
                case RelicId.ThunderSeal: return "Thunder Seal";
                case RelicId.UnbreakableWill: return "Unbreakable Will";
                case RelicId.GoldenSeal: return "Golden Seal";
                case RelicId.CalmMind: return "Calm Mind";
                case RelicId.MerchantPouch: return "Merchant Pouch";
                case RelicId.CrimsonBrush: return "Crimson Brush";
                case RelicId.BrokenSealEcho: return "Broken Seal Echo";
                case RelicId.InkHeart: return "Ink Heart";
                case RelicId.CrimsonSpark: return "Crimson Spark";
                case RelicId.GoldenBrushTip: return "Golden Brush Tip";
                default: return relic.displayName;
            }
        }

        public static string GetRelicDescription(RelicData relic)
        {
            if (relic == null) return string.Empty;
            if (!IsEnglish) return relic.description;

            switch (relic.id)
            {
                case RelicId.InkArmor: return "Gain +12 Shield at the start of every battle.";
                case RelicId.SharpBrush: return "Every 3rd consecutive draw deals +35% bonus damage.";
                case RelicId.IronEarth: return "Earth (土) grants +5 extra Shield.";
                case RelicId.EmberSeal: return "Flame (火) deals +30% bonus damage.";
                case RelicId.MasterSlash: return "Slash (一) deals +3 flat bonus damage.";
                case RelicId.BloodCalligraphy: return "Heal +10 HP after every combat victory.";
                case RelicId.ThunderSeal: return "Suppress (下) deals +10 bonus damage.";
                case RelicId.UnbreakableWill: return "Below 40% HP, all attack spells deal +25% damage.";
                case RelicId.GoldenSeal: return "Every Perfect Draw (85%+) grants +4 Shield.";
                case RelicId.CalmMind: return "Once per battle, a failed draw won't reset your streak.";
                case RelicId.MerchantPouch: return "Earn +35% more Koban from Normal & Elite battles.";
                case RelicId.CrimsonBrush: return "Start each battle dealing 10 damage and Flow x1.";
                case RelicId.BrokenSealEcho: return "Breaking an enemy shield deals +18 dmg and grants +1 Focus.";
                case RelicId.InkHeart: return "At FOCUS x3, every successful draw grants +5 Shield.";
                case RelicId.CrimsonSpark: return "Flame (火) & Venom (天) deal +25% dmg; Perfect draws add +6 dmg.";
                case RelicId.GoldenBrushTip: return "Gain +12 extra Koban per victory and +25% Campfire healing.";
                default: return relic.description;
            }
        }

        private readonly struct Entry
        {
            public readonly string Tr;
            public readonly string En;
            public Entry(string tr, string en) { Tr = tr; En = en; }
        }

        private static readonly Dictionary<string, Entry> Table = new Dictionary<string, Entry>(StringComparer.Ordinal)
        {
            // --- Main Menu & Career ---
            { "menu_play", new Entry("Oyna (Yeni Koşu)", "Play (New Run)") },
            { "menu_dojo", new Entry("Dojo (Pratik)", "Dojo (Practice)") },
            { "menu_codex", new Entry("Kanji Rehberi", "Kanji Codex") },
            { "menu_quit", new Entry("Çıkış", "Quit") },
            { "menu_settings", new Entry("Ayarlar", "Settings") },
            { "menu_career", new Entry("Zafer: {0}  •  En İyi Kat: {1}  •  Rekor Akış: x{2}{3}", "Victories: {0}  •  Best Floor: {1}  •  Best Streak: x{2}{3}") },
            { "menu_career_curse", new Entry("  •  En Yüksek Lanet: {0}", "  •  Max Curse: {0}") },

            // --- Ascension / Curse ---
            { "asc_0_name", new Entry("Normal", "Normal") },
            { "asc_1_name", new Entry("Lanet I", "Curse I") },
            { "asc_2_name", new Entry("Lanet II", "Curse II") },
            { "asc_3_name", new Entry("Lanet III", "Curse III") },
            { "asc_0_sum", new Entry("Standart koşu kuralları", "Standard run rules") },
            { "asc_1_sum", new Entry("Düşmanlar +%15 Can, +%10 Hasar", "Enemies +15% HP, +10% Damage") },
            { "asc_2_sum", new Entry("Düşmanlar +%15 Can, +%10 Hasar • 85 HP", "Enemies +15% HP, +10% Dmg • 85 HP") },
            { "asc_3_sum", new Entry("Düşmanlar +%25 Can, +%20 Hasar • 85 HP • +%20 Fiyat", "Enemies +25% HP, +20% Dmg • 85 HP • +20% Cost") },
            { "asc_tag_short", new Entry("L{0}", "C{0}") },

            // --- Settings & Pause ---
            { "settings_title", new Entry("AYARLAR", "SETTINGS") },
            { "settings_music", new Entry("Ambiyans / Müzik", "Music / Ambience") },
            { "settings_sfx", new Entry("Efekt (SFX) Sesi", "SFX Volume") },
            { "settings_shake", new Entry("Ekran Sarsıntısı", "Screen Shake") },
            { "settings_haptics", new Entry("Dokunmatik Titreşim", "Haptic Feedback") },
            { "settings_lang", new Entry("Dil: Türkçe", "Language: English") },
            { "settings_replay_tut", new Entry("Eğitimi Tekrarla", "Replay Tutorial") },
            { "settings_close", new Entry("Kapat", "Close") },
            { "state_on", new Entry("Açık", "On") },
            { "state_off", new Entry("Kapalı", "Off") },
            { "audio_btn_on", new Entry("Ses: Açık", "Audio: On") },
            { "audio_btn_off", new Entry("Ses: Kapalı", "Audio: Off") },
            { "haptics_btn_on", new Entry("Titreşim: Açık", "Haptics: On") },
            { "haptics_btn_off", new Entry("Titreşim: Kapalı", "Haptics: Off") },
            { "pause_title", new Entry("DURAKLATILDI", "PAUSED") },
            { "pause_resume", new Entry("Devam Et", "Resume") },
            { "pause_sfx_vol", new Entry("Ses Seviyesi: %{0}", "Volume: {0}%") },
            { "pause_main_menu", new Entry("Ana Menüye Dön", "Main Menu") },

            // --- Combat HUD & Floating Text ---
            { "enemy_default", new Entry("Düşman", "Enemy") },
            { "hud_shield", new Entry("Kalkan: {0}", "Shield: {0}") },
            { "hud_shield_plus", new Entry("Kalkan: +{0}", "Shield: +{0}") },
            { "hud_shield_both", new Entry("Kalkan: {0} (+{1})", "Shield: {0} (+{1})") },
            { "hud_enemy_shield", new Entry("Kalkan: {0}", "Shield: {0}") },
            { "hud_armor", new Entry("[Zırh: {0}]", "[Armor: {0}]") },
            { "hud_elite", new Entry("[ELİT]", "[ELITE]") },
            { "hud_phase2", new Entry("[FAZ II]", "[PHASE II]") },
            { "hud_enraged", new Entry("[ÖFKELİ!]", "[ENRAGED!]") },
            { "hud_intent_attack", new Entry("Saldırı: {0}", "Attack: {0}") },
            { "hud_intent_emperor", new Entry("İmparator Kesiği: {0}", "Emperor Slash: {0}") },
            { "hud_intent_ritual", new Entry("Ritüel (Kalkan + Şifa)", "Ritual (Shield + Heal)") },
            { "hud_intent_iron_shield", new Entry("Demir Kalkan: +{0}", "Iron Shield: +{0}") },
            { "hud_intent_heavy_strike", new Entry("Ağır Darbe: {0}", "Heavy Strike: {0}") },
            { "hud_intent_twin", new Entry("Çift Hançer: {0}x{1}", "Twin Daggers: {0}x{1}") },
            { "hud_focus_badge", new Entry("ODAK x{0} (+%{1})", "FOCUS x{0} (+{1}%)") },
            { "hud_flow_badge", new Entry("Akış x{0}", "Flow x{0}") },
            { "hud_flow_badge_pct", new Entry("Akış x{0} (+%{1})", "Flow x{0} (+{1}%)") },
            { "ft_perfect", new Entry("Mükemmel!", "Perfect!") },
            { "ft_suppressed", new Entry("BASTIRILDI!", "SUPPRESSED!") },
            { "ft_guard_broken", new Entry("SAVUNMA KIRILDI!", "GUARD BROKEN!") },
            { "ft_shield_hit", new Entry("KALKAN -{0}", "SHIELD -{0}") },
            { "ft_shield_gain", new Entry("+{0} KALKAN", "+{0} SHIELD") },
            { "ft_blocked", new Entry("BLOKLANDI!", "BLOCKED!") },
            { "ft_cooldown", new Entry("BEKLEMEDE", "ON COOLDOWN") },
            { "ft_retry", new Entry("Tekrar dene", "Try again") },
            { "ft_phase2_default", new Entry("FAZ II — MÜREKKEP TUTULMASI!", "PHASE II — INK ECLIPSE!") },
            { "ft_ritual", new Entry("+{0} Kalkan  +{1} HP", "+{0} Shield  +{1} HP") },
            { "ft_iron_shield", new Entry("DEMİR KALKAN +{0}", "IRON SHIELD +{0}") },
            { "ft_flow_saved", new Entry("Akış Korundu!", "Streak Saved!") },
            { "ft_echo", new Entry("YANKI -18! (+1 ODAK)", "ECHO -18! (+1 FOCUS)") },

            // --- Victory / Defeat & Run Stats ---
            { "res_run_victory", new Entry("KOŞU ZAFERİ!", "RUN VICTORY!") },
            { "res_defeat", new Entry("YENİLGİ", "DEFEAT") },
            { "res_victory_koban", new Entry("ZAFER!\n+{0} Koban", "VICTORY!\n+{0} Koban") },
            { "res_elite_koban", new Entry("ELİT ZAFERİ!\n+{0} Koban", "ELITE VICTORY!\n+{0} Koban") },
            { "res_replay", new Entry("Tekrar Oyna", "Play Again") },
            { "res_return_map", new Entry("Haritaya Dön", "Return to Map") },
            { "res_restart", new Entry("Yeniden Başla", "Restart") },
            { "stats_difficulty", new Entry("Zorluk: <color=#B3261E>{0}</color>\n", "Difficulty: <color=#B3261E>{0}</color>\n") },
            { "stats_time", new Entry("Süre: {0}", "Time: {0}") },
            { "stats_casts", new Entry("Çizilen Mühür: {0} ({1} Mükemmel)", "Seals Drawn: {0} ({1} Perfect)") },
            { "stats_accuracy", new Entry("Ort. Doğruluk: %{0}", "Avg. Accuracy: {0}%") },
            { "stats_max_flow", new Entry("En Yüksek Akış: x{0}{1}", "Best Streak: x{0}{1}") },
            { "stats_new_record", new Entry("  <color=#D4A359>YENİ REKOR!</color>", "  <color=#D4A359>NEW RECORD!</color>") },
            { "stats_new_tag", new Entry(" <color=#D4A359>(YENİ!)</color>", " <color=#D4A359>(NEW!)</color>") },
            { "stats_progress", new Entry("İlerleme: {0} Düşman • Kat {1}{2}", "Progress: {0} Foes • Floor {1}{2}") },
            { "stats_sharpen", new Entry("\nMürekkep Bileme: +{0} Hasar", "\nInk Sharpen: +{0} Damage") },
            { "stats_new_curse", new Entry("\n<color=#D4A359>YENİ ZORLUK AÇILDI: LANET {0}!</color>", "\n<color=#D4A359>NEW DIFFICULTY UNLOCKED: CURSE {0}!</color>") },

            // --- Tutorial ---
            { "tut_skip", new Entry("Atla", "Skip") },
            { "tut_step1", new Entry("Saldırmak için soldan sağa çiz (Kesik — 一)", "Swipe left to right to attack (Slash — 一)") },
            { "tut_great", new Entry("Harika!", "Great!") },
            { "tut_step2", new Entry("Düşman saldırmak üzere! Kalkan kazanmak için Toprak (土) çiz.", "Enemy incoming! Draw Earth (土) to raise a Shield.") },
            { "tut_shield_ready", new Entry("Kalkan hazır!", "Shield ready!") },
            { "tut_step3", new Entry("Mükemmel! Şimdi öğrendiğin büyülerle Mürekkep Gölgesi'ni yen.", "Excellent! Now defeat the Ink Shade with your seals.") },
            { "tut_complete_title", new Entry("Eğitim Tamamlandı!", "Tutorial Complete!") },
            { "tut_complete_sub", new Entry("Mühür çizmenin temelini öğrendin. Artık koşuya hazırsın!", "You've mastered the basics of seal drawing. Ready for your run!") },
            { "tut_continue", new Entry("Ana Menüye Geç", "Go to Main Menu") },
            { "tut_fail_hint", new Entry("İpucu: Şekli görmek için alttaki mühre dokun", "Tip: Tap a seal below to preview its strokes") },

            // --- Map ---
            { "map_floor", new Entry("Kat: {0}/{1}", "Floor: {0}/{1}") },
            { "map_node_combat", new Entry("Savaş", "Battle") },
            { "map_node_elite", new Entry("Elit", "Elite") },
            { "map_node_rest", new Entry("Kamp", "Camp") },
            { "map_node_chest", new Entry("Sandık", "Chest") },
            { "map_node_shrine", new Entry("Tapınak", "Shrine") },
            { "map_node_merchant", new Entry("Tüccar", "Shop") },
            { "map_node_boss", new Entry("Boss", "Boss") },

            // --- Merchant ---
            { "merch_title", new Entry("GEZGİN TÜCCAR", "WANDERING MERCHANT") },
            { "merch_koban", new Entry("{0} Koban", "{0} Koban") },
            { "merch_sold", new Entry("SATILDI", "SOLD") },
            { "merch_full_hp", new Entry("Can Dolu", "Full HP") },
            { "merch_maxhp_name", new Entry("+{0} Maks. Can", "+{0} Max HP") },
            { "merch_maxhp_desc", new Entry("Maksimum canın kalıcı +{0} artar ve yenilenir.", "Permanently gain +{0} Max HP and heal it.") },
            { "merch_sharpen_name", new Entry("Mürekkep Bileme", "Ink Sharpening") },
            { "merch_sharpen_desc", new Entry("Koşu boyu tüm saldırı büyülerine +{0} Hasar.", "+{0} Damage to all attack spells for this run.") },
            { "merch_potion_name", new Entry("Şifa İksiri", "Healing Potion") },
            { "merch_potion_desc", new Entry("+{0} HP yeniler.", "Restores +{0} HP.") },

            // --- Campfire & Upgrades ---
            { "camp_title", new Entry("KAMP ATEŞİ", "CAMPFIRE") },
            { "camp_status_bonus", new Entry("HP: {0} / {1}  •  Mürekkep Bileme: +{2} Hasar", "HP: {0} / {1}  •  Sharpen: +{2} Dmg") },
            { "camp_rest_btn", new Entry("Dinlen\n+{0} HP Yenile", "Rest\nRestore +{0} HP") },
            { "camp_upgrade_btn", new Entry("Mürekkep Bile (Kanji Yükselt)\nBir büyüyü Seviye II (+) yap", "Hone Ink (Upgrade Kanji)\nUpgrade a seal to Tier II (+)") },
            { "camp_mastered_btn", new Entry("Tüm Kanjiler Usta\n+10 Maksimum Can Kazan", "All Kanji Mastered\nGain +10 Max HP") },
            { "camp_rest_outcome", new Entry("+{0} HP yenilendi!", "Restored +{0} HP!") },
            { "camp_mastered_outcome", new Entry("Tüm Kanjiler Usta! +10 Maksimum Can kazanıldı.", "All Kanji Mastered! Gained +10 Max HP.") },
            { "camp_upgraded_outcome", new Entry("{0} → {0}+ yükseltildi!\n{1}", "Upgraded {0} → {0}+!\n{1}") },
            { "camp_back", new Entry("Geri", "Back") },
            { "upg_shield", new Entry("Seviye II: +%35 Kalkan", "Tier II: +35% Shield") },
            { "upg_stun", new Entry("Seviye II: +%25 Hasar & Bastırma", "Tier II: +25% Damage & Pushback") },
            { "upg_heal", new Entry("Seviye II: +%35 İyileşme", "Tier II: +35% Healing") },
            { "upg_poison", new Entry("Seviye II: +%30 Anlık & Zehir Hasarı", "Tier II: +30% Hit & Venom Damage") },
            { "upg_attack", new Entry("Seviye II: +%30 Hasar", "Tier II: +30% Damage") },

            // --- Chest, Relic Draft & Codex ---
            { "chest_title_spell", new Entry("Sandıktan Çıkan Büyü", "Sealed Spell Found") },
            { "chest_title_reward", new Entry("Sandık Ödülü", "Chest Reward") },
            { "chest_tap_hint", new Entry("MÜHRÜ AÇMAK İÇİN DOKUN", "TAP TO BREAK THE SEAL") },
            { "chest_open_btn", new Entry("SANDIĞI AÇ", "OPEN CHEST") },
            { "chest_claim_btn", new Entry("Al ve Devam Et", "Claim & Continue") },
            { "chest_fallback_heal", new Entry("Tüm büyüler açık! +{0} HP yenilenir.", "All spells unlocked! Restores +{0} HP.") },
            { "chest_fallback_maxhp", new Entry("Canın dolu! Maksimum canın kalıcı +{0} artar.", "HP is full! Permanently gain +{0} Max HP.") },
            { "relic_draft_title", new Entry("BİR TILSIM SEÇ", "CHOOSE A RELIC") },
            { "codex_title", new Entry("KANJİ REHBERİ", "KANJI CODEX") },
            { "codex_strokes", new Entry("{0} hamle", "{0} strokes") },
            { "codex_locked", new Entry("Kilitli", "Locked") },
            { "spell_desc_attack", new Entry("{0} Hasar verir.", "Deals {0} Damage.") },
            { "spell_desc_shield", new Entry("+{0} Kalkan yükü kazandırır.", "Grants +{0} Shield charge.") },
            { "spell_desc_stun", new Entry("{0} Hasar + saldırıyı %{1} geri iter.", "{0} Dmg + pushes attack back {1}%.") },
            { "spell_desc_poison", new Entry("{0} Hasar + {2} sn boyunca sn başı {1} zehir.", "{0} Dmg + {1} armor-piercing Venom/s for {2}s.") },
            { "spell_desc_heal", new Entry("+{0} HP iyileştirir.", "Restores +{0} HP.") },
            { "spell_desc_execute", new Entry("{0} Hasar (düşman <= %{2} HP ise {1}!).", "{0} Dmg ({1}! if foe <= {2}% HP).") },

            // --- Dojo ---
            { "dojo_title", new Entry("DOJO", "DOJO") },
            { "dojo_setup_title", new Entry("DOJO HAZIRLIĞI", "DOJO SETUP") },
            { "dojo_enemy_header", new Entry("Düşman Seç", "Select Enemy") },
            { "dojo_mode_header", new Entry("Düşman Modu", "Enemy Mode") },
            { "dojo_passive_btn", new Entry("Pasif (Hedef)", "Passive (Dummy)") },
            { "dojo_aggressive_btn", new Entry("Saldırgan (Düello)", "Aggressive (Duel)") },
            { "dojo_passive_desc", new Entry("Düşman saldırmaz; büyüleri ve hasarı serbestçe dene.", "Enemy won't attack; freely practice seals and combos.") },
            { "dojo_aggressive_desc", new Entry("Düşman saldırır; kalkan ve şifayı gerçek zamanda test et.", "Enemy attacks normally; practice timing shields & heals.") },
            { "dojo_start_btn", new Entry("Başla", "Start") },
            { "dojo_back_menu", new Entry("Menüye Dön", "Menu") },
            { "dojo_change_btn", new Entry("Değiştir", "Change") },
            { "dojo_guide_on", new Entry("Rehber: Açık", "Guide: On") },
            { "dojo_guide_off", new Entry("Rehber: Kapalı", "Guide: Off") },
            { "dojo_tag_armor", new Entry(" | Zırh {0}", " | Armor {0}") },
            { "dojo_tag_ritual", new Entry(" | Ritüel", " | Ritual") },
            { "dojo_tag_iron_shield", new Entry(" | Demir Kalkan", " | Iron Shield") },
            { "dojo_tag_twin", new Entry(" | Çift Hançer", " | Twin Daggers") },
            { "dojo_tag_boss", new Entry(" | Boss", " | Boss") },

            // --- 8 Shrines ---
            { "shrine_0_title", new Entry("Kanlı Sunak", "Blood Altar") },
            { "shrine_0_desc", new Entry("Kızıl mürekkeple lekelenmiş taş bir sunak seni çağırıyor.", "A stone altar stained with crimson ink beckons you.") },
            { "shrine_0_a_ok", new Entry("Kan Akıt (-18 HP → Tılsım Seç)", "Offer Blood (-18 HP → Choose Relic)") },
            { "shrine_0_a_no", new Entry("Kan Akıt (Yetersiz Can)", "Offer Blood (Not Enough HP)") },
            { "shrine_0_b", new Entry("Sessizce Dua Et (+12 HP)", "Pray Quietly (+12 HP)") },
            { "shrine_0_out_all", new Entry("Tüm Tılsımlar zaten açık! +15 Maksimum Can kazanıldı.", "All Relics owned! Gained +15 Max HP.") },
            { "shrine_0_out_b", new Entry("Sakin bir nefes aldın. +12 HP yenilendi.", "You take a calm breath. Restored +12 HP.") },

            { "shrine_1_title", new Entry("Eski Kaligrafın Mezarı", "Old Calligrapher's Grave") },
            { "shrine_1_desc", new Entry("Yosun tutmuş bir taşın üzerinde hâlâ ıslak duran bir fırça var.", "A brush still glistening with wet ink rests atop a mossy stone.") },
            { "shrine_1_a_ok", new Entry("Mürekkep Yemini (-12 HP → +18 Maks. Can)", "Ink Oath (-12 HP → +18 Max HP)") },
            { "shrine_1_a_no", new Entry("Mürekkep Yemini (Yetersiz Can)", "Ink Oath (Not Enough HP)") },
            { "shrine_1_b", new Entry("Saygıyla Eğil (+18 HP)", "Bow Respectfully (+18 HP)") },
            { "shrine_1_out_a", new Entry("+18 Maksimum Can kazanıldı!", "Gained +18 Max HP!") },
            { "shrine_1_out_b", new Entry("Eski ustanın huzuru seni sardı. +18 HP yenilendi.", "The old master's peace embraces you. Restored +18 HP.") },

            { "shrine_2_title", new Entry("Mürekkep Pınarı", "Ink Spring") },
            { "shrine_2_desc", new Entry("Siyah suyun derinliklerinde altın bir parıltı titreşiyor.", "A golden shimmer flickers beneath the dark waters.") },
            { "shrine_2_a", new Entry("Derinlerden İç (%50 Tam Can + Tılsım / %50 -15 HP)", "Drink Deep (50% Full HP + Relic / 50% -15 HP)") },
            { "shrine_2_b", new Entry("Yüzünü Yıka (+20 HP)", "Wash Your Face (+20 HP)") },
            { "shrine_2_out_lucky", new Entry("Altın parıltı seni kutsadı! Canın tamamen doldu.", "The golden glow blesses you! HP fully restored.") },
            { "shrine_2_out_unlucky", new Entry("Lanet! Siyah mürekkep seni yaktı. -15 HP", "Cursed! Black ink burns you. -15 HP.") },
            { "shrine_2_out_b", new Entry("Serin pınar yorgunluğunu aldı. +20 HP yenilendi.", "Cool waters ease your fatigue. Restored +20 HP.") },

            { "shrine_3_title", new Entry("Altın Dilek Kuyusu", "Golden Wishing Well") },
            { "shrine_3_desc", new Entry("Yosun tutmuş taş kuyunun dibinde eski altın sikkeler parlıyor...", "Ancient gold coins gleam at the bottom of a mossy well...") },
            { "shrine_3_a_ok", new Entry("Dilek Tut (-25 Koban → Tılsım Seç)", "Make a Wish (-25 Koban → Choose Relic)") },
            { "shrine_3_a_no", new Entry("Dilek Tut (Yetersiz Koban: 25)", "Make a Wish (Need 25 Koban)") },
            { "shrine_3_b", new Entry("Kuyudan Su İç (+25 HP)", "Drink Well Water (+25 HP)") },
            { "shrine_3_c", new Entry("Uzaklaş", "Walk Away") },
            { "shrine_3_out_b", new Entry("Serin kuyu suyu gücünü tazeledi. +25 HP yenilendi.", "Cool well water restores your strength. +25 HP.") },

            { "shrine_4_title", new Entry("Eski Mürekkep Ocağı", "Ancient Ink Forge") },
            { "shrine_4_desc", new Entry("Terk edilmiş bir atölyede hâlâ sıcak korların üzerinde kara mürekkep kaynıyor...", "In an abandoned workshop, black ink still boils over glowing embers...") },
            { "shrine_4_a_ok", new Entry("Fırçayı Kızgın Mürekkeple Döv (-15 HP → +3 Hasar)", "Temper Brush (-15 HP → +3 Damage)") },
            { "shrine_4_a_no", new Entry("Fırçayı Döv (Yetersiz Can)", "Temper Brush (Not Enough HP)") },
            { "shrine_4_b", new Entry("Külleri Karıştır (+35 Koban)", "Sift the Ashes (+35 Koban)") },
            { "shrine_4_c", new Entry("Kısa Bir Mola Ver (+10 HP)", "Take a Short Rest (+10 HP)") },
            { "shrine_4_out_a", new Entry("Kızgın mürekkep fırçana işledi! Tüm saldırılara +3 Hasar.", "Hot ink infuses your brush! +3 Damage to all attacks.") },
            { "shrine_4_out_b", new Entry("Küllerin arasında altın sikkeler buldun! +35 Koban.", "You found gold coins in the ashes! +35 Koban.") },
            { "shrine_4_out_c", new Entry("Ocağın sıcaklığı yorgunluğunu aldı. +10 HP yenilendi.", "The forge's warmth eases your weariness. +10 HP.") },

            { "shrine_5_title", new Entry("Gezgin Keşişin Sınavı", "Wandering Monk's Trial") },
            { "shrine_5_desc", new Entry("Sislerin içinden sessiz bir keşiş belirip sana iki mühür uzatıyor...", "A silent monk emerges from the mist, offering two seals...") },
            { "shrine_5_a_ok", new Entry("Yaşamından Fedakârlık Et (-10 Maks. Can → +40 Koban & Tılsım)", "Sacrifice Vitality (-10 Max HP → +40 Koban & Relic)") },
            { "shrine_5_a_no", new Entry("Fedakârlık Et (Maks. Can Yetersiz)", "Sacrifice (Max HP Too Low)") },
            { "shrine_5_b_ok", new Entry("Bağış Yap (-20 Koban → +15 Maks. Can & +15 HP)", "Donate (-20 Koban → +15 Max HP & +15 HP)") },
            { "shrine_5_b_no", new Entry("Bağış Yap (Yetersiz Koban: 20)", "Donate (Need 20 Koban)") },
            { "shrine_5_c", new Entry("Başınla Selamlayıp Geç", "Bow and Pass") },
            { "shrine_5_out_a_all", new Entry("Fedakârlığın ödüllendirildi! +40 Koban (Tüm Tılsımlar zaten açık).", "Your sacrifice is rewarded! +40 Koban (All Relics owned).") },
            { "shrine_5_out_b", new Entry("Keşişin duası yaşam gücünü artırdı! +15 Maks. Can ve +15 HP.", "The monk's blessing strengthens you! +15 Max HP & +15 HP.") },

            { "shrine_6_title", new Entry("Unutulmuş Fırça Tapınağı", "Forgotten Brush Shrine") },
            { "shrine_6_desc", new Entry("Taş sunağın üzerinde hâlâ ıslak mürekkeple parlayan eski bir usta fırçası duruyor.", "An ancient master's brush rests on the altar, still gleaming with fresh ink.") },
            { "shrine_6_a", new Entry("Mürekkep Yemini Et (-15 HP → Rastgele Kanji+ Yükselt)", "Swear Ink Oath (-15 HP → Upgrade Random Kanji+)") },
            { "shrine_6_b", new Entry("Sessizce Dua Et (+30 Koban & +10 HP)", "Pray Quietly (+30 Koban & +10 HP)") },
            { "shrine_6_out_upg", new Entry("{0} → {0}+ (Seviye II) yükseltildi!", "Upgraded {0} → {0}+ (Tier II)!") },
            { "shrine_6_out_all", new Entry("Tüm Kanjiler zaten Usta! +15 Maksimum Can kazanıldı.", "All Kanji already Mastered! Gained +15 Max HP.") },
            { "shrine_6_out_b", new Entry("Sunağın huzuru sana eşlik etti. +30 Koban ve +10 HP.", "The shrine's serenity stays with you. +30 Koban & +10 HP.") },

            { "shrine_7_title", new Entry("Kırık Kılıç Sunağı", "Broken Blade Altar") },
            { "shrine_7_desc", new Entry("Savaş alanında saplı kalmış kırık bir katananın dibinde eski altın paralar ve mühürlü bir kese parlıyor.", "At the base of a shattered katana, old gold coins and a sealed pouch glint.") },
            { "shrine_7_a_ok", new Entry("Kılıca Adak Sun (-25 Koban → Rastgele Tılsım)", "Offer Tribute (-25 Koban → Random Relic)") },
            { "shrine_7_a_no", new Entry("Kılıca Adak Sun (Yetersiz Koban: 25)", "Offer Tribute (Need 25 Koban)") },
            { "shrine_7_b_ok", new Entry("Sunağı Yağmala (-12 HP → +65 Koban)", "Loot the Altar (-12 HP → +65 Koban)") },
            { "shrine_7_b_no", new Entry("Sunağı Yağmala (Yetersiz Can)", "Loot the Altar (Not Enough HP)") },
            { "shrine_7_c", new Entry("Yoluna Devam Et", "Move On") },
            { "shrine_7_out_relic", new Entry("Yeni Tılsım kazanıldı: {0}!\n{1}", "New Relic gained: {0}!\n{1}") },
            { "shrine_7_out_loot", new Entry("Keskin kabza elini kesti ama keseyi kaptın! -12 HP, +65 Koban.", "The jagged hilt cuts your hand, but you seize the pouch! -12 HP, +65 Koban.") }
        };

        public static int KeyCount => Table.Count;
    }
}
