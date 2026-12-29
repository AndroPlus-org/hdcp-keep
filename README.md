# hdcp-keep

Windowsで動画配信サイト(Prime Video、Netflixなど)を開いた瞬間に、画面が一瞬まっ暗になる現象を防ぐ小さな常駐プログラムです。

[English](#english)

![動画サイトを開いたときの暗転を防ぐ](docs/eyecatch.png)

## 仕組み

著作権保護された動画を開くと、ブラウザーがディスプレイ出力の保護機能(HDCP)をオンにするよう要求します。GPUとモニターの組み合わせによっては、この要求のたびに認証に失敗し、画面が暗転します。

hdcp-keepは、Windows標準のOutput Protection Manager (OPM) APIで先にHDCPをオンにし、そのまま保持します。すでにオンなので、動画サイトを開いても認証のやり直しが起きません。**著作権保護を外すツールではなく、常に有効にしておくツールです。**

- HDCPの要求には `OPM_PROTECTION_TYPE_TYPE_ENFORCEMENT_HDCP` (0x20) を使います。開発環境では、通常の `OPM_PROTECTION_TYPE_HDCP` (0x8) は認証に失敗し、0x20は成功しました。
- 5秒ごとに実際のHDCPの状態を確認し、切れていたら取り直します。
- 有効化に失敗したときは、暗転の繰り返しを避けるため10分待って再試行します。
- 通信はしません。設定ファイルやレジストリも書き換えません。

## 使い方

1. [Releases](https://github.com/AndroPlus-org/hdcp-keep/releases/latest) から `hdcp-keep.exe` をダウンロードし、好きなフォルダーに置く
2. `Win + R` で `shell:startup` を開き、`hdcp-keep.exe` のショートカットを入れる
3. サインインし直す(すぐ使うなら `hdcp-keep.exe` をダブルクリック)

ウィンドウは表示されません。やめるときはショートカットを削除し、タスクマネージャーで `hdcp-keep` を終了します。

## 動作環境と制限

- Windows 10 / 11 (64bit)、.NET Framework 4.6以降(標準搭載)
- 動作確認は次の1環境のみ: Windows 11、Intel Core Ultra 7 265の内蔵GPU、INNOCN 32M2V (DisplayPort、4K 143Hz)、Vivaldi 8.1でPrime Videoを表示
- 対象はメインディスプレイのみ
- 起動時や、HDCPが切れて取り直すときに1回暗転することがあります
- 0x20の要求に対応していないGPUやモニターでは効果がありません
- 署名していないため、SmartScreenの警告が出ることがあります

## ビルド

Windows標準のC#コンパイラーだけでビルドできます。

```powershell
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /platform:x64 /optimize hdcp-keep.cs
```

## English

A tiny Windows background program that stops the monitor from briefly going black when you open a DRM-protected streaming site.

On some GPU and monitor combinations, the browser's request to turn on HDCP fails to authenticate every time, and the screen blanks. hdcp-keep turns HDCP on beforehand through the Windows Output Protection Manager API and holds it, so nothing has to be renegotiated. It keeps content protection **enabled**; it does not bypass it.

**Usage:** download `hdcp-keep.exe` from [Releases](https://github.com/AndroPlus-org/hdcp-keep/releases/latest), put a shortcut to it in `shell:startup`, and sign in again. To remove it, delete the shortcut and end `hdcp-keep` in Task Manager.

**Limits:** primary display only. Tested on a single setup (Windows 11, Intel Core Ultra 7 265 iGPU, INNOCN 32M2V over DisplayPort, Vivaldi 8.1). The screen may blank once when HDCP is first enabled or has to be re-enabled.

## License

[MIT](LICENSE)
