# Stutter Sherlock

"Bilgisayarım neden kasıyor?" sorusu için hafif bir Windows tanı aracı.
A lightweight Windows tool that helps find why your PC stutters.

## Kurulum / Install
`StutterSherlockSetup.exe` dosyasını çalıştır (internet gerekir). Gerekirse .NET 8 SDK kurulur, program bilgisayarda derlenir ve `%APPDATA%\StutterSherlock` klasörüne konur.
Run the setup (internet required). It installs the .NET 8 SDK if missing and builds the app into `%APPDATA%\StutterSherlock`.

## Özellikler / Features
- Takılma, donma, FPS ve ağ gecikmesi takibi / stutter, freeze, FPS and network lag tracking
- Gecikmeler ekranı: zamanlayıcı, DPC, ISR, page fault / latency screen
- Onaylı ve geri alınabilir ayar düzeltmeleri / confirmed, reversible fixes
- PC tarama, Türkçe ve İngilizce / PC scan, Turkish and English

**FPS ölç / Measure FPS:** Programı yönetici olarak yeniden açar; DirectX oyunlarının saniyedeki kare sayısını ve geç gelen kareleri ölçer. Sürücü (DPC/ISR) ölçümü de bu modda çalışır.

## Release notes
### v1.1.0
- Yeni **Gecikmeler** ekranı ve sürücü adı gösterimi (yönetici).
- **Sorunu çöz**: güç planı, USB askı, PCIe tasarrufu, Xbox kaydı. İki aşamalı onay, geri yükleme noktası seçeneği ve geri alma.
- Sürücü sorunlarında hiçbir şey değiştirilmez.
- New latency screen, confirmed and reversible fixes, restore point option. Driver problems are only reported.

### v1.0.0
- İlk sürüm / first release.

## Lisans / License
MIT. Uses ScottPlot (MIT) and Microsoft.Diagnostics.Tracing.TraceEvent (MIT).
