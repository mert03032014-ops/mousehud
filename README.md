# MouseHUD

**A tiny overlay for the corner of your screen that shows your mouse's polling rate, latency, speed and DPI, plus the keys and buttons you press.** No installer, a single ~45 KB exe.

![MouseHUD overlay](screenshot.png)

## What it shows
- **Polling rate (Hz)** and the **latency the mouse adds** (report interval: 1000 Hz = 1 ms, 125 Hz = 8 ms).
- **Speed** in cm/s (after you set your DPI) with the recent peak. Before that, cursor speed in px/s.
- **DPI**, measured with a ruler or typed in.
- **Mouse buttons:** left, right, middle, back, forward and the scroll wheel light up on a little mouse drawing.
- **CPS:** left clicks per second.
- **Keys** you press, e.g. `Ctrl + Shift + A`. Good for streams and tutorials. Can be turned off.

The overlay lets clicks pass through, never takes focus, and doesn't appear in Alt+Tab, so it won't get in the way of games. It works over windowed and borderless games, but not over exclusive fullscreen.

## How to use
1. Download `MouseHUD.exe` from the [Releases](../../releases) page and double-click it. The overlay appears at the top right.
2. Everything else is in its **tray icon** (bottom right, near the clock). Right-click it:
   - **Mouse test (Hz, latency):** move the mouse fast in circles over the window. The result is saved to the overlay. (Left-clicking the tray icon also opens it.)
   - **Measure DPI…:** press Start, slide the mouse exactly 10 cm along a ruler (or the long edge of a credit card, 8.56 cm), then press Enter. Or just type your DPI.
   - **Corner**, **Show keys**, **Hide** and **Exit**.
3. **Ctrl+Alt+H** hides or shows the overlay.

### Why is there a separate mouse test?
Since 2023, Windows 11 limits background apps to about 125 updates per second from the mouse (it still delivers all of the movement, just bundled together). So an app in the background cannot see a 1000 Hz mouse as 1000 Hz. While the test window is in front, Windows sends every report and the measurement is exact. The overlay then shows that result. A `?` after the Hz value means it hasn't been confirmed with the test yet. Speed, DPI, buttons and keys are not affected by this.

### What "latency" means here
It is the delay the mouse itself adds by reporting only every few milliseconds. Total "click to screen" latency also includes the game and the monitor, and needs special hardware to measure.

Windows may show an "unknown publisher" warning because the exe is not signed: click **More info → Run anyway**. Settings are saved in `%APPDATA%\MouseHUD`. Nothing is sent anywhere, and keys are never written to disk.

The interface is in English, or in Turkish when Windows is set to Turkish.

## Build it yourself
Nothing to install. The .NET compiler that ships with Windows is enough:

```powershell
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -codepage:65001 -target:winexe -out:MouseHUD.exe -r:System.Windows.Forms.dll -r:System.Drawing.dll MouseHUD.cs
```

---

## Türkçe

**Ekranın köşesinde farenin Hz'ini, gecikmesini, hızını, DPI'ını ve bastığın tuşları gösteren küçük panel.** Kurulum yok, tek exe (~45 KB). Windows Türkçeyse arayüz Türkçe açılır.

- **Hz ve gecikme:** 1000 Hz = 1 ms, 125 Hz = 8 ms.
- **Hız:** DPI'ı girince cm/s, girmeden önce px/s. Yanında son en yüksek değer.
- **DPI:** cetvelle ölç ya da bildiğin değeri yaz.
- **Fare tuşları:** sol, sağ, orta, geri, ileri ve tekerlek küçük fare çiziminde yanar. **CPS:** saniyedeki sol tık sayısı.
- **Klavye:** bastığın tuşlar, ör. `Ctrl + Shift + A`. Yayın ve anlatım videoları için. İstersen kapatılır.

Panel tıklamaları geçirir, odağı çalmaz, Alt+Tab'da görünmez. Pencereli ve kenarlıksız tam ekran oyunların üstünde çalışır, özel (exclusive) tam ekranda görünmez.

**Kullanım:**
1. [Releases](../../releases) sayfasından `MouseHUD.exe`yi indir ve çift tıkla. Panel sağ üstte çıkar.
2. Ayarlar saatin yanındaki **tepsi simgesinde** (sağ tık):
   - **Fare testi:** pencerenin üstünde fareyi hızlı hızlı daire çizer gibi oynat.
   - **DPI ölç:** Başla'ya bas, fareyi cetvel boyunca tam 10 cm kaydır (ya da kredi kartının uzun kenarı, 8.56 cm), Enter'a bas.
   - **Köşe**, **Tuşları göster**, **Gizle**, **Çıkış**.
3. **Ctrl+Alt+H** paneli gizler ya da gösterir.

**Neden ayrı test var?** Windows 11, arka plandaki uygulamalara fare verisini saniyede yaklaşık 125 kez gönderiyor. Hareketin tamamı yine geliyor, sadece paketlenmiş halde. Bu yüzden arka plandaki bir uygulama 1000 Hz fareyi 1000 Hz göremez. Test penceresi öndeyken ölçüm tam doğru olur ve panel o sonucu gösterir. Hz'in yanındaki `?` henüz testle doğrulanmadı demek. Hız, DPI ve tuşlar bundan etkilenmez.

**Buradaki "gecikme":** farenin kendi rapor aralığından gelen gecikme. Tıklamadan ekrana kadar olan toplam gecikmeye oyun ve monitör de eklenir; onu ölçmek özel donanım ister.

"Bilinmeyen yayımcı" uyarısında **Ek bilgi → Yine de çalıştır**. Ayarlar `%APPDATA%\MouseHUD` içinde durur. Hiçbir yere bir şey gönderilmez, tuşlar diske yazılmaz.

## License / Lisans
MIT
