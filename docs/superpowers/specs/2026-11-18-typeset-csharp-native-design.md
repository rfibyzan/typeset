# Typeset v2: C# Native (Win32) — Desain

Tanggal: 2026-11-18
Status: draf, menunggu persetujuan

## Latar belakang dan alasan

Typeset dipakai untuk memformat laporan di Microsoft Word. Satu laporan
memakai beberapa format sekaligus, misalnya:

- **Laprak**: paragraf penjelasan, Times New Roman 12, line spacing 1.5, justify.
- **Kode**: blok kode, Courier New 10, line spacing 1.0, rata kiri.
- **Kode Sisipan**: potongan kode di dalam kalimat. Font Courier New 10, tapi
  spacing, perataan, dan style tidak diubah (flag `11010011`), sehingga
  paragrafnya tetap mengikuti format laporan.

Untuk berpindah format, pengguna mengganti preset aktif lewat popup switcher
(Win+Shift+Z), lalu menekan Ctrl+Shift+F. Ada dua masalah:

1. **Popup lambat.** `ShowPresetSwitcher()` membuat jendela baru dan
   menyalakan WebView2 setiap kali hotkey ditekan, lalu
   `CloseSwitcherGui()` menghancurkannya lagi.
2. **Memilih preset butuh banyak langkah**: ketik nama atau tekan panah,
   lalu Enter.

Pengguna juga ingin Typeset **seringan Glide** (`D:\Kodingan\GitHub\Glide`,
C# NativeAOT, UI Win32 digambar sendiri, 3,1 MB saat diam). Typeset AHK
sekarang memakai 28,5 MB, ditambah proses WebView2 saat jendelanya hidup.

## Tujuan

- Menulis ulang Typeset sebagai program C# NativeAOT dengan UI Win32 yang
  digambar sendiri, tanpa WebView, mengikuti pendekatan Glide.
- Mencapai **semua fitur yang ada di Typeset AHK 1.0.17**, yaitu versi
  `Typeset.exe` yang dipakai pengguna sekarang.

> **Baseline = 1.0.17, bukan 1.0.15.** `doc-formatter.ahk` dan
> `update.json` di repo masih 1.0.15, sedangkan `Typeset.exe` (17 Okt)
> berisi `APP_VERSION := "1.0.17"`, dan `typeset.ini` pengguna ditulis
> oleh 1.0.17. UI 1.0.17 ada di `ui/` yang belum di-commit. Kalau ada
> perbedaan antara 1.0.15 dan 1.0.17, perilaku 1.0.17 yang berlaku.
> **Sumber 1.0.17** diambil dari script yang tertanam di `Typeset.exe`
> dan disimpan di `backup/doc-formatter-1.0.17-from-exe.ahk`. Isinya
> 3.904 baris, tanpa komentar dan indentasi, dan sudah termasuk
> `WebView2.ahk` dan file include lainnya. Inilah acuan perilaku
> v2. Perbedaan yang sudah diketahui:
> - Caption punya spacing, bold/italic, dan flags 7 atau 8 digit
>   sendiri. Line spacing **tidak** dipaksa 1.0.
> - `CycleHeading` sudah menerapkan field Heading dari preset.
> - Default shortcut: Switcher=Win+Shift+Z, Menu=Win+Shift+X.
> - Opsi `[Settings] SmartInline` (default 1). **Dibuang di v2 atas
>   keputusan pengguna** (lihat Keputusan pengguna no. 8).
- Popup preset muncul instan, dan setiap preset dipilih dengan satu huruf
  yang dekat dengan tangan kiri.
- Preset dan pengaturan pengguna terbawa utuh, tanpa perlu diisi ulang.
- RAM saat diam setara Glide. Target: di bawah 15 MB working set saat
  semua jendela tertutup.

## Bukan tujuan

- Menebak format secara otomatis, misalnya mendeteksi kode sisipan dari
  bentuk seleksi. **Pengguna menolak ini secara eksplisit**: format selalu
  dipilih sendiri oleh pengguna.
- Mengubah arti "preset aktif" atau cara kerja caption dan heading.
- Shortcut langsung per preset (Ctrl+Alt+1, dan seterusnya). Bisa
  dipertimbangkan nanti, tapi tidak masuk lingkup ini.

## Anti-tujuan (gagal walaupun secara teknis berjalan)

- Preset, caption, shortcut, atau tema pengguna hilang atau berubah saat
  pindah dari AHK.
- Popup masih terasa ada jeda.
- RAM saat diam membengkak karena memakai WebView, WPF, atau WinUI.
- Huruf preset bergeser sendiri, sehingga muscle memory pengguna rusak.

## Kendala

- **Masa transisi.** Selama v2 belum lengkap, termasuk Settings, pengguna
  tetap memakai Typeset AHK. Keduanya tidak dijalankan bersamaan, tapi
  harus bisa bergantian memakai data yang sama.
- **Data.** Semua data disimpan di `typeset.ini` (UTF-16 LE dengan BOM,
  ditulis lewat Win32 `WritePrivateProfileString` oleh AHK). Cadangannya
  ada di `backup/typeset-2026-11-18.ini`.
- **Word.** Dikontrol lewat COM (`Word.Application` yang aktif). NativeAOT
  tidak mendukung `dynamic` untuk COM, jadi pemanggilan IDispatch harus
  ditulis manual.
- **Hanya Windows**, tanpa hak admin, tanpa installer. Cukup satu exe yang
  diekstrak dari zip.

## Pendekatan yang dipertimbangkan

| Pendekatan | Trade-off | Status |
|---|---|---|
| Popup WebView yang tetap dihidupkan dan disembunyikan, di AHK | Paling sedikit perubahan, tapi tetap memakan puluhan MB, dan masalah fokus WebView tetap ada | Ditolak |
| Popup native AHK di Typeset sekarang | RAM tambahan di bawah 1 MB, tapi aplikasi secara keseluruhan tetap ~28 MB plus WebView untuk Settings | Ditolak, karena pengguna ingin seluruh aplikasi seringan Glide |
| C# dengan WPF/WinUI | Mudah dibuat cantik, tapi 60–150 MB lebih | Ditolak |
| C# dengan popup native, Settings tetap HTML di WebView sesuai kebutuhan | Ringan saat diam dan memakai ulang `ui/index.html` | Ditolak, karena **pengguna memilih seluruhnya Win32** |
| **C# NativeAOT, seluruh UI Win32 digambar sendiri (seperti Glide)** | Paling ringan dan tanpa ketergantungan WebView, tapi semua komponen UI dibuat sendiri, jadi effort-nya terbesar | **Dipilih pengguna** |

Untuk memilih preset di popup, ini yang dipertimbangkan:

| Pendekatan | Status |
|---|---|
| Angka 1–9 | Ditolak pengguna, karena tangan harus menjangkau terlalu jauh dari Win+Shift+Z |
| Tahan Win+Shift lalu tekan Z berulang (gaya Alt+Tab) | Ditolak, karena preset ke-3 butuh beberapa kali tekan dan harus melihat sorotan dulu |
| **Huruf tetap dekat tangan kiri** | **Dipilih** |

## Keputusan pengguna

1. **Seluruh UI Win32**, termasuk Settings. Tidak ada WebView.
2. **Popup hanya mengganti preset aktif**, sama seperti sekarang. Popup
   **tidak** langsung menerapkan format. Format tetap diterapkan lewat
   Ctrl+Shift+F.
3. Memilih preset di popup memakai **huruf dekat tangan kiri**, bukan angka.
4. Polanya **banyak preset dalam satu daftar** yang dipakai bergantian di
   satu dokumen, bukan dikelompokkan per jenis dokumen.
5. Caption tabel, caption gambar, dan heading **tetap bagian dari setiap
   preset** dan mengikuti preset aktif. Tidak ada preset terpisah untuk
   tabel atau gambar.
6. **Preset yang sudah ada tidak boleh perlu diisi ulang.**
7. **Typeset AHK tetap dipakai** sampai v2 lengkap.
8. **Smart Inline Format dibuang.** Ctrl+Shift+F selalu menerapkan semua
   properti preset yang toggle-nya menyala, apa pun bentuk seleksinya.
   Kebutuhan kode sisipan dipenuhi oleh preset "Kode Sisipan". Key
   `SmartInline` di `typeset.ini` diabaikan tapi tidak dihapus, karena
   1.0.17 masih membacanya selama masa transisi.

## Desain

### Penyimpanan: `typeset.ini` tetap menjadi sumber data (keputusan saya)

v2 membaca dan menulis `typeset.ini` yang sama, dengan format yang sama,
lewat `GetPrivateProfileStringW` dan `WritePrivateProfileStringW`, yaitu
API yang juga dipakai AHK. Dengan begitu:

- Tidak ada proses impor, karena data langsung terbaca.
- Pengguna bisa kembali ke AHK kapan saja tanpa kehilangan apa pun, sesuai
  kendala masa transisi.
- Data baru milik v2 disimpan di section baru yang diabaikan oleh AHK.

Yang harus terbaca, sesuai `ParsePresetConfig` dan `ParseCaptionConfig`
di `doc-formatter.ahk`:

- `[Settings]`: `ActivePreset`, `Theme` (dark/light), `AlwaysOnTop`.
- `[Presets]`: empat varian format
  - v2: `font|size|spacing|before|after|color|align|flags8|style`, dengan
    flags8 = font, size, style, color, spacing, align, before, after.
  - 8 kolom (lama, ada bold/italic).
  - 7 kolom baru (`#color` / align).
  - 7 kolom kuno.
- `[Captions_<preset>]`: `Tabel`, `Gambar`, `Heading`. Format pack caption
  dan heading mengikuti `ParseCaptionConfig` serta `parsePackCaption` dan
  `parsePackHeading` di `ui/index.html`. Section lama `[CaptionTabel]` dan
  `[CaptionGambar]` dipakai sebagai cadangan.
- `[Shortcuts]`: `Format`, `Switcher`, `CapTable`, `CapFig`, `Heading`
  (khusus modifier, panah kiri/kanan), `Menu`, dalam format tampil seperti
  `Ctrl+Shift+F`.
- `[LastUsed]`: timestamp `yyyyMMddHHmmss`.
- Section baru `[PresetKeys]`, berisi `<nama preset>=<huruf>`.

v2 menulis dengan aturan yang sama dengan AHK, misalnya `LastUsed`
diperbarui saat preset diaktifkan, sehingga file tetap terbaca oleh AHK.
`doc_formatter.ini` (nama lama) tetap dimigrasikan seperti di AHK.

### Popup preset (Switcher)

```
┌──────────────────────────────┐
│  Typeset                  / ⌕│
├──────────────────────────────┤
│  A   Laprak            ●     │   ● = preset aktif
│  S   Kode                    │
│  D   Kode Sisipan            │
│  F   TP                      │
│  ·   Lampiran                │   tanpa huruf (preset ke-15+)
└──────────────────────────────┘
   huruf: aktifkan · / cari · Esc batal
```

- Jendela dibuat **sekali saat start** dan disembunyikan. Hotkey hanya
  memunculkan jendela itu. Menutupnya hanya menyembunyikannya, tidak
  menghancurkannya. Ini teknik yang sama dengan `SearchWindow` di Glide.
- **Tekan huruf**: preset itu menjadi aktif (`ActivePreset` dan `LastUsed`
  ditulis), popup tertutup, dan muncul toast "Active preset: X".
  **Format tidak diterapkan.**
- Enter dan panah atas/bawah tetap berfungsi seperti sekarang.
- `/` mengaktifkan kotak pencarian. Mengetik di sana memfilter nama preset,
  lalu Enter mengaktifkan preset yang disorot.
- Esc, klik di luar popup, atau popup kehilangan fokus akan menyembunyikan
  popup.
- Menekan hotkey lagi saat popup terbuka akan menyembunyikannya (keputusan
  saya).
- **Huruf dibaca setelah modifier dilepas** (keputusan saya). Selama Win
  masih ditahan, huruf diabaikan, karena Win+Shift+S adalah Snipping Tool
  dan tidak bisa diblokir dengan andal. Popup cukup memakai jendela biasa
  yang menerima fokus, tanpa low-level keyboard hook.
- Hotkey Switcher selalu memakai Win/Ctrl/Alt, sedangkan huruf preset
  ditekan tanpa modifier. Jadi keduanya tidak bentrok walaupun hotkey-nya
  memakai huruf yang ada di daftar, misalnya Win+Shift+F.
- Waktu "last used" di setiap baris dipertahankan seperti di switcher
  sekarang (keputusan saya).

**Pemberian huruf (keputusan saya, bisa diubah):**

- Urutan huruf: `A S D F G Q W E R T X C V B`, total 14 huruf, semuanya
  dekat tangan kiri. `Z` tidak dipakai karena berdekatan dengan hotkey.
- Preset yang belum punya huruf otomatis mendapat huruf kosong pertama
  dalam urutan itu, lalu disimpan ke `[PresetKeys]`.
- **Huruf tidak pernah bergeser sendiri.** Menghapus atau menambah preset
  tidak mengubah huruf preset lain.
- Huruf bisa diganti di Settings. Huruf yang sudah dipakai preset lain
  ditolak dengan peringatan.
- Kalau semua 14 huruf sudah terpakai, preset berikutnya tidak mendapat
  huruf dan hanya bisa dijangkau lewat `/`.
- Kalau AHK me-rename atau menghapus preset, entri `[PresetKeys]` bisa
  menjadi basi. v2 mengabaikan entri yang presetnya tidak ada lagi, dan
  menganggap preset yang belum terdaftar sebagai preset baru.

### Menerapkan format ke Word

Perilakunya sama persis dengan AHK 1.0.15:

- **Format (Ctrl+Shift+F)** menerapkan preset aktif ke `Selection`, dengan
  menghormati flags8. Aturan line spacing sama: 1.0 menjadi rule 0, 1.5
  menjadi 1, 2.0 menjadi 2, 1.15 menjadi rule 5 dengan 13.8 pt, dan nilai
  lain menjadi `LineSpacing = n*12`.
- **Caption Tabel/Gambar (Ctrl+Shift+T / G)** memakai
  `Captions_<preset aktif>` dengan cadangan section lama. Spacing, style,
  dan flags 7 atau 8 digit per caption mengikuti 1.0.17.
- **Heading cycler (modifier + panah kanan/kiri)** naik atau turun Heading
  1–9 dan Normal lewat `Selection.Style = -(level+1)`, lalu menerapkan
  field `Heading` dari preset aktif sesuai toggle-nya, seperti 1.0.17.
- Setiap aksi dibungkus satu Undo Record di Word (`BeginWordUndo` /
  `EndWordUndo`), sehingga satu Ctrl+Z membatalkan satu aksi Typeset.
- Pesan error sama: "Select text in Word first.",
  "Create a preset in Typeset first.", dan seterusnya.

### Jendela Settings (Win32, digambar sendiri)

Fungsinya setara dengan `ui/index.html` 1.0.17, yaitu versi di working
tree yang belum di-commit. Identitas visualnya dipertahankan: tema gelap/terang, font
Geist, title bar dengan logo [T] dan badge preset aktif, serta rail kiri.

- **Body Text**:
  - Daftar preset: tambah, rename (dengan pengecekan nama ganda), hapus.
  - Font (bisa diketik atau dipilih dari daftar font yang terpasang),
    ukuran, style (none/b/i/bi), warna (palet dan picker), spacing,
    before/after, perataan. Setiap properti punya toggle.
  - Preview dokumen.
  - **Baru:** huruf popup untuk preset ini.
- **Caption & Heading**: segmen Table/Figure/Heading per preset, dengan
  field dan toggle yang sama seperti sekarang, plus preview.
- **Settings**:
  - Shortcut global yang bisa direkam ulang, dengan penolakan kalau
    bentrok.
  - Tema dan Always-on-Top.
  - Export/Import preset ke JSON, dengan format file yang sama agar backup
    lama tetap bisa diimpor.
  - Reset config.
  - Kartu Update Available.
- Dirty bar dengan Save (Ctrl+S) dan Revert (Esc).
- Toast di dalam jendela untuk varian ok/error/info.

### Fitur lain

- **Tray**: klik kiri membuka Settings, menu Exit.
- **Saat start**, Settings terbuka otomatis, seperti AHK (keputusan saya).
- **Toast native** di pojok kanan bawah monitor tempat kursor berada,
  dengan titik berwarna emerald/rose/gray, durasi 1,2 detik (3,5 detik
  untuk error), dan muncul tanpa mencuri fokus. Toast hanya tampil saat
  Settings tertutup atau diminimize.
- **Font aplikasi**: Geist didaftarkan ke font store pengguna, seperti
  `InstallAppFonts`.
- **Single instance.**
- **Auto-update** lewat `update.json` di repo `rfibyzan/typeset`, dengan
  download di latar belakang, progress, batal, lalu memasang diri saat
  restart tanpa menyentuh `typeset.ini`. Kartu Update Available juga
  menampilkan titik merah di rail.

### RAM

- Saat diam, semua jendela kecuali popup tersembunyi dihancurkan atau tidak
  dibuat. Settings dibuat saat dibuka dan dibebaskan saat ditutup.
- Kalau perlu, working set dipangkas setelah jendela ditutup, seperti
  `MemoryTrimmer` di Glide.
- Target: di bawah 15 MB saat diam, dicek dengan pengukuran seperti di
  `PROGRESS.md` milik Glide.

### Rilis dan migrasi

- Kode v2 dikembangkan di repo `rfibyzan/typeset` pada branch terpisah
  (keputusan saya). `main` dan `update.json` tetap untuk AHK sampai v2
  siap, sehingga pengguna AHK tidak ikut ter-update ke versi yang belum
  jadi.
- Saat v2 siap, versi 2.0.0 dirilis lewat jalur update yang sama. Updater
  AHK (1.0.15 dan 1.0.17) memasang update dengan
  `robocopy /E /XF *.ini` dari isi zip ke folder instalasi, lalu
  menjalankan ulang `Typeset.exe`. File lama tidak dihapus, jadi pada
  start pertama v2 sendiri yang membersihkan `ui/`, `WebView2Loader.dll`,
  `64bit/`, dan `WebView2.ahk` kalau ada (keputusan saya).
- v2 membaca semua format yang pernah ditulis 1.0.x, karena pengguna
  publik masih di 1.0.15 sedangkan pengguna ini di 1.0.17. Saat menulis,
  v2 memakai format 1.0.17.

## Diserahkan ke builder

- Struktur solusi C#, misalnya pola Glide `Core` + `App`.
- Cara memanggil IDispatch Word di NativeAOT.
- Teknik menggambar (GDI/DrawText seperti Glide, atau Direct2D) selama
  tetap di bawah target RAM.
- Detail visual komponen, selama identitas visualnya mengikuti Typeset
  1.0.15.
- Strategi pengujian. Minimal: parser semua format preset diuji dengan
  `backup/typeset-2026-11-18.ini` dan varian format lama, plus round-trip
  tulis-baca yang tetap terbaca oleh AHK.
