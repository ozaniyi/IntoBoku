# IntoBoku (印と墨)

**Sumi-e Pixel-Art Kanji-Drawing Roguelike for Android**

*IntoBoku* (*Seal & Ink*) is a vertical (`9:16`) real-time roguelike where every spell is cast by drawing Japanese Kanji directly on screen with a sumi-e calligraphy brush. Time your strokes against enemy intents, chain accurate seals into Focus combos, collect Relics across 9 escalating floors, and face the Dark Shogun.

---

## Features

- **Real-Time Kanji Spellcasting:** Draw 7 distinct JLPT N5 Kanji (`一`, `土`, `下`, `火`, `天`, `十`, `大`) recognized via a custom multi-stroke `$P` point-cloud recognizer, rendered with a velocity-sensitive dynamic Sumi-e pixel-art ink brush and micro-splatter trail.
- **Perfect Draw & Focus Combo (`Focus x3`):** Drawing with `85%+` accuracy triggers a **Perfect Draw** (`+20%` power), builds your **Focus** combo up to `Focus x3`, and rewards tactical **Shield Breaks** with an attack timer pushback.
- **9-Floor Roguelike Map & 3 Thematic Zones:** Chart your path through Combat, Elite, Chest, Shrine, Campfire, and Wandering Merchant nodes across three handcrafted pixel-art zones:
  1. *Misty Bamboo Forest*
  2. *Crimson Temple Courtyard*
  3. *Dark Shogun Castle*
- **7 Pixel-Art Enemies & Boss Phase II:** Battle 7 distinct archetypes with custom `48×48` idle, attack, and shield animations—culminating in the **Dark Shogun**, who awakens into **Phase II — Ink Eclipse** at `50%` HP.
- **Deep Roguelike Progression:**
  - **16 Relics** with draw, combo, shield, and economy synergies
  - **8 Non-Repeating Shrine Events** with risk-reward choices
  - **Campfire Kanji `+` Upgrades** (Level I → Level II) alongside Rest & Ink Sharpening
  - **Wandering Merchant** powered by the Koban gold economy
  - **Ink Curse (Ascension 0–3)** unlockable difficulty tiers
- **Interactive Tutorial & Dojo Practice Mode:** A 3-step first-launch tutorial introduces combat naturally, while the **Dojo** lets players practice any Kanji against any of the 7 enemies in Passive or Duel mode.
- **Dynamic Audio & Sumi-e Game Feel:** 3-track dynamic Japanese music (Menu / Battle / Boss) with smooth dual-source crossfade, custom Sumi-e SFX, micro-hitstop, screen shake, and layered Android haptics.
- **Instant Bilingual Support:** Seamless **English / Türkçe** localization with zero external dependencies and instant switching from the Main Menu or Settings.

---

## Download (itch.io)

- **Android APK (v1.0.0):(https://ozaniyi.itch.io/intoboku)

---

## Screenshots / Trailer

- **Gameplay Trailer:** *(link coming soon)*
- **Screenshots:** *(screenshots coming soon)*

---

## Tech Stack

- **Engine:** Unity 6 (`IL2CPP` / `ARM64`, 2D URP, Portrait `9:16` with `SafeAreaFitter`)
- **Language:** C# (zero-dependency `$P` gesture recognition & custom localization)
- **Art:** Aseprite (`48×48` character sprites, `24×24` UI/Kanji/Relic icons, `180×160` zone backgrounds, 9-slice Sumi-e frames)

---

## License

- **Source Code (`Assets/_Project/Scripts/`):** Licensed under the [MIT License](LICENSE).
- **Art & Audio Assets (`Assets/_Project/Art/`, `Assets/_Project/Audio/`):** All Rights Reserved. See [LICENSE](LICENSE) for details.

---

## Türkçe Özet

**IntoBoku (印と墨)**, Android için geliştirilmiş dikey (`9:16`) Sumi-e pixel-art tarzında gerçek zamanlı bir **Kanji çizimli roguelike** oyunudur. Oyuncular ekrana dinamik mürekkep fırçasıyla 7 farklı Kanji büyüsü çizerek 3 farklı bölgeden (*Sisli Bambu Ormanı*, *Kızıl Tapınak Avlusu*, *Karanlık Şogun Kalesi*) oluşan 9 katlı haritada ilerler; 16 Tılsım, 8 Tapınak olayı, Kamp Ateşi Kanji `+` yükseltmeleri, Gezgin Tüccar, interaktif eğitim, Dojo pratik modu, 3 parçalı dinamik Japon müziği ve anlık **Türkçe / İngilizce** dil desteğiyle **Karanlık Şogun**'a meydan okur.
