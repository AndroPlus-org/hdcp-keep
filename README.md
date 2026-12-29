# hdcp-keep

Windowsで動画配信サイト(Prime Video、Netflixなど)を開いた瞬間に、画面が一瞬まっ暗になる現象を防ぐ小さな常駐プログラムです。

[English](#english)

![動画サイトを開いたときの暗転を防ぐ](docs/eyecatch.png)

## 仕組み

著作権保護された動画を開くと、ブラウザーがディスプレイ出力の保護機能(HDCP)をオンにするよう要求します。GPUとモニターの組み合わせによっては、このときの認証に失敗し、画面が暗転します。

hdcp-keepは、Windows標準のOutput Protection Manager (OPM) APIで先にHDCPをオンにし、そのまま保持します。すでにオンなので、動画サイトを開いても認証のやり直しが起きません。**著作権保護を外すツールではなく、常に有効にしておくツールです。**

- 開発環境では、PCの起動後、最初の2回は認証に失敗し、3回目で映像出力が作り直され、4回目から成功し続けました。このため、サインイン直後に成功するまで続けて試します。
- 5秒ごとに実際のHDCPの状態を確認し、切れていたら取り直します。
- 6回続けて失敗した場合、一度も成功していなければ終了し、成功したことがあれば10分おきに試します。
- 通信はしません。設定ファイルやレジストリも書き換えません。

## 使い方

1. [Releases](https://github.com/AndroPlus-org/hdcp-keep/releases/latest) から `hdcp-keep.exe` をダウンロードし、好きなフォルダーに置く
2. `Win + R` で `shell:startup` を開き、`hdcp-keep.exe` のショートカットを入れる
3. サインインし直す(すぐ使うなら `hdcp-keep.exe` をダブルクリック)

ウィンドウは表示されません。やめるときはショートカットを削除し、タスクマネージャーで `hdcp-keep` を終了します。

> **v1.0.0の不具合:** 認証に失敗すると再試行まで10分待つため、サインインの約10分後に暗転することがあります。上記の動作に直したv1.0.1を、動作確認後に公開します。

## 動作環境と制限

- Windows 10 / 11 (64bit)、.NET Framework 4.6以降(標準搭載)
- 動作確認は次の1環境のみ: Windows 11、Intel Core Ultra 7 265の内蔵GPU、INNOCN 32M2V (DisplayPort、4K 143Hz)、Vivaldi 8.1でPrime Videoを表示
- 対象はメインディスプレイのみ
- サインイン直後の10〜15秒ほどの間に、数回暗転することがあります。HDCPが切れて取り直すときにも暗転することがあります
- HDCPの認証に一度も成功しない環境では効果がありません
- 署名していないため、SmartScreenの警告が出ることがあります

## ビルド

Windows標準のC#コンパイラーだけでビルドできます。

```powershell
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /platform:x64 /optimize hdcp-keep.cs
```

## English

A tiny Windows background program that stops the monitor from briefly going black when you open a DRM-protected streaming site.

On some GPU and monitor combinations, HDCP authentication fails when the browser asks for it, and the screen blanks. hdcp-keep turns HDCP on beforehand through the Windows Output Protection Manager API and holds it, so nothing has to be renegotiated. It keeps content protection **enabled**; it does not bypass it.

**Usage:** download `hdcp-keep.exe` from [Releases](https://github.com/AndroPlus-org/hdcp-keep/releases/latest), put a shortcut to it in `shell:startup`, and sign in again. To remove it, delete the shortcut and end `hdcp-keep` in Task Manager.

**Limits:** primary display only. Tested on a single setup (Windows 11, Intel Core Ultra 7 265 iGPU, INNOCN 32M2V over DisplayPort, Vivaldi 8.1). The screen may blank a few times in the first 10-15 seconds after sign-in, and again if HDCP has to be re-enabled. Known issue in v1.0.0: it waits 10 minutes before retrying, so the screen may blank about 10 minutes after sign-in. v1.0.1 will fix this once verified.

## License

[MIT](LICENSE)
