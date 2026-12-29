Glance Monitor 0.5.3 / Windows x64 試作版

1. ZIP を展開して GlanceMonitor.exe を起動します。インストール・管理者権限は不要です。
2. 初回は横に並んだモニターのいちばん右の作業領域の右下に表示します。
3. 初期状態ではクリックを背後のアプリに通します。位置・サイズを変えるときは、
   通知領域（隠れている場合は ∧ を開く）のアイコンを右クリックして Disable click-through をオンにします。
   四隅をドラッグすると幅・高さを調整、中央をドラッグすると移動できます。
   実際にドラッグを完了したときに保存され、続けて調整できます。チェックを外すとクリック透過に戻ります。再起動時は透過が有効です。
4. トレイの Appearance... から背景の透明度 (0–100%) を調整できます。
   OK で保存、Cancel で元に戻ります。枠線はなく、数字とラベルは透けません。
5. Exit で終了できます。フルスクリーンでは常に非表示になります。
   全画面判定は前面ウィンドウの位置とサイズを使う簡易判定です。

CPU・GPU・MEM・DISK の現在値だけをおおむね1秒ごとに更新します。
85%以上の項目だけ数字の色が変わります。カウンターの準備中・取得不可は — 表示です。
GPUは同じエンジンのプロセス別使用率を足し、全GPUで最大のエンジン使用率を表示します。
DISKは物理ディスク別のアイドル率を100から引いた値の最大です。空き容量ではありません。

通信・履歴はありません。
自動起動は初期状態でオフです。トレイの Start at sign-in をオンにすると、
次回から今の Windows ユーザーでサインインしたときに起動します（管理者権限不要）。
登録先は Windows の現在のユーザーのスタートアップ設定です。アプリを移動した場合、
移動先の EXE を起動して Use this copy at sign-in を選ぶと起動先が更新されます。
削除する前は Start at sign-in をオフにしてください。Windows 側で起動を無効にした
場合は、Windows の「設定 → アプリ → スタートアップ」から有効にしてください。
以前の位置・大きさ・透明度は引き継がれます。
指定モニターが一時的に外れた場合は別の画面へ退避し、復帰したら指定位置へ戻ります。
退避や透明度の変更だけでは指定位置を上書きしません。
%LOCALAPPDATA%\GlanceMonitor に位置 (position.txt) と外観 (appearance.txt) を保存します。
更新する場合は、前のアプリをトレイの Exit で終了してからこの版を起動してください。
Windows 11 x64 と標準の .NET Framework 4.8 系を想定しています。
実行ファイルは未署名です。コンパイルと設定・数値集計の単体テストは済みましたが、
Windows 実機での GPU / DISK カウンター・透過・ドラッグ・サインイン時の起動は未確認です。

Build.ps1 は Windows の .NET Framework 付属 C# コンパイラで同じフォルダーに EXE を作ります。
Test.ps1 は集計、外観、リサイズ、自動起動設定、位置復元の単体試験を実行します。
Microsoft の Windows API 資料:
https://learn.microsoft.com/en-us/windows/win32/api/pdh/nf-pdh-pdhgetformattedcounterarrayw
https://learn.microsoft.com/en-us/windows/win32/api/pdh/nf-pdh-pdhaddenglishcounterw
https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features
https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-updatelayeredwindow
https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys
