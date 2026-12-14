# VR Pit Stop Simulator (Unity + PICO 4)

Simulasi VR interaktif bertema *Pit Stop* balap mobil F1 menggunakan **Unity 2022.3 LTS (URP)**, **XR Interaction Toolkit (2.6.5)**, dan **PICO Unity Integration SDK (OS 5 v3.4.0)** untuk perangkat **PICO 4**.

## Fitur Utama
- Mobil F1 melaju masuk dari `titik_masuk` ke area *pit stop* dan berhenti tepat di depan pemain.
- Lepas 2 ban lama dan pasang 2 ban baru secara interaktif (`XR Grab Interactable` & `XR Socket Interactor`).
- Papan monitor UI *World Space* (`Papan_Timer_PitStop`) dengan penghitung waktu *real-time* dan tombol `RESET` yang muncul setelah mobil melaju keluar ke `titik_keluar`.

## Struktur Inti Proyek
- `Assets/` — Scene (`SampleScene.unity`), skrip (`PitStopManager.cs`), model 3D (Kenney CarKit & CircuitKit), dan sample XRI.
- `Packages/` — Daftar dependensi paket Unity (`manifest.json`).
- `ProjectSettings/` — Pengaturan XR Plug-in Management (PICO), Android Build, URP, dan Input System.

## Catatan Menjalankan Proyek Setelah Clone
1. Pastikan menggunakan **Unity 2022.3 LTS** dengan modul **Android Build Support (OpenJDK, Android SDK & NDK)**.
2. Unduh **PICO Unity Integration SDK (cabang PICO OS 5 v3.4.0)** dari PICO Developer Portal, lalu ekstrak ke disk lokal.
3. Buka proyek lewat Unity Hub; jika paket `com.unity.xr.picoxr` belum terhubung, arahkan ulang lewat **Window -> Package Manager -> `+` -> Add package from disk... -> pilih `package.json`** dari folder PICO SDK v3.4.0.
4. *(Untuk build `.apk`)* Pasang kembali file `user.keystore` pada **Project Settings -> Player -> Publishing Settings**.
