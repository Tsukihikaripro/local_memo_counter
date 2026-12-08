using System.Globalization;
using MemoCounter.Core.Models;

namespace MemoCounter.App;

internal static class UiText
{
    private static readonly Dictionary<string, (string Chinese, string Japanese)> Translations =
        new(StringComparer.Ordinal)
        {
            ["MemoCounter — Sticky Counters & Notepad"] = ("MemoCounter — 便签计数器与记事本", "MemoCounter — 付箋カウンターとメモ"),
            ["MemoCounter — Windows 11 Sticky Counter & Notepad"] = ("MemoCounter — Windows 11 便签计数器与记事本", "MemoCounter — Windows 11 付箋カウンターとメモ"),
            ["Counters & Sticky Memos"] = ("计数器与便签", "カウンターと付箋メモ"),
            ["Open MemoCounter Dashboard"] = ("打开 MemoCounter 仪表盘", "MemoCounter ダッシュボードを開く"),
            ["Exit MemoCounter"] = ("退出 MemoCounter", "MemoCounter を終了"),

            ["All Counters"] = ("所有计数器", "すべてのカウンター"),
            ["Pinned Counters"] = ("已固定的计数器", "ピン留めしたカウンター"),
            ["Urgent / Due"] = ("紧急 / 到期", "緊急 / 期限到来"),
            ["Archived"] = ("已归档", "アーカイブ済み"),
            ["📊  All Counters"] = ("📊  所有计数器", "📊  すべてのカウンター"),
            ["📌  Pinned Counters"] = ("📌  已固定的计数器", "📌  ピン留めしたカウンター"),
            ["🔔  Urgent / Due"] = ("🔔  紧急 / 到期", "🔔  緊急 / 期限到来"),
            ["🗄️  Archived"] = ("🗄️  已归档", "🗄️  アーカイブ済み"),
            ["⚙️  Settings & Export"] = ("⚙️  设置与导出", "⚙️  設定とエクスポート"),
            ["Filter counters (All Counters, Pinned Counters, Urgent / Due, Archived, or Category)"] = ("筛选计数器（所有、已固定、紧急 / 到期、已归档或按类别）", "カウンターを絞り込む（すべて、ピン留め、緊急 / 期限到来、アーカイブ済み、またはカテゴリ）"),

            ["New counter name..."] = ("新计数器名称...", "新しいカウンター名..."),
            ["New Counter Title"] = ("新计数器标题", "新しいカウンターのタイトル"),
            ["What are you counting for? (Memo)..."] = ("要记录什么？（备注）...", "何を数えますか？（メモ）..."),
            ["Initial Memo / Note for this counter"] = ("此计数器的初始备注 / 笔记", "このカウンターの初期メモ"),
            ["+ Add"] = ("+ 添加", "+ 追加"),
            ["Create counter with title and memo"] = ("使用标题和备注创建计数器", "タイトルとメモでカウンターを作成"),
            ["Counter"] = ("计数器", "カウンター"),
            ["New Counter"] = ("新计数器", "新しいカウンター"),
            ["No notes yet..."] = ("还没有笔记...", "まだメモはありません..."),

            ["Hide Left Sidebar"] = ("隐藏左侧边栏", "左サイドバーを隠す"),
            ["Show Left Sidebar"] = ("显示左侧边栏", "左サイドバーを表示"),
            ["Change card color theme"] = ("更改卡片颜色主题", "カードのカラーテーマを変更"),
            ["Cycle Sticky Color Theme"] = ("切换便签颜色主题", "付箋のカラーテーマを切り替え"),
            ["Pin / Unpin counter"] = ("固定 / 取消固定计数器", "カウンターをピン留め / 解除"),
            ["Float as Always-on-Top Sticky Note Window"] = ("浮动为置顶便签窗口", "最前面に表示する付箋ウィンドウとして開く"),
            ["Toggle Always-on-Top"] = ("切换置顶显示", "常に手前に表示を切り替え"),
            ["Dock back to Dashboard"] = ("停靠回仪表盘", "ダッシュボードに戻す"),
            ["Delete counter"] = ("删除计数器", "カウンターを削除"),
            ["Delete '{0}' and all of its history? This cannot be undone."] = ("要删除“{0}”及其全部历史记录吗？此操作无法撤销。", "「{0}」とその履歴をすべて削除しますか？この操作は元に戻せません。"),

            ["Decrement"] = ("减少", "減らす"),
            ["Increment"] = ("增加", "増やす"),
            ["Decrement counter"] = ("减少计数", "カウンターを減らす"),
            ["Increment counter"] = ("增加计数", "カウンターを増やす"),
            ["↶ Undo"] = ("↶ 撤销", "↶ 元に戻す"),
            ["Undo Last Step"] = ("撤销上一步", "直前の操作を元に戻す"),
            ["↺ Reset"] = ("↺ 重置", "↺ リセット"),
            ["Reset Counter"] = ("重置计数器", "カウンターをリセット"),
            ["Reset Counter to Initial Value"] = ("将计数器重置为初始值", "カウンターを初期値に戻す"),
            ["Counter Memo / Notepad (saves automatically)"] = ("计数器备注 / 记事本（自动保存）", "カウンターのメモ（自動保存）"),
            ["Memo / Notepad (type directly here; saves automatically)"] = ("备注 / 记事本（在此直接输入；自动保存）", "メモ（ここに直接入力すると自動保存されます）"),
            ["Write memo / notes here..."] = ("在此填写备注 / 笔记...", "ここにメモを入力..."),
            ["Optional step note for next +/- (press Enter to save to latest step)"] = ("下一次 +/- 的可选步骤备注（按 Enter 保存到最新步骤）", "次の +/- 用の任意メモ（Enter で最新の操作に保存）"),
            ["Optional 1-line step note for next +/- (or press Enter to save)"] = ("下一次 +/- 的可选单行步骤备注（或按 Enter 保存）", "次の +/- 用の任意の1行メモ（または Enter で保存）"),
            ["Step note (optional)..."] = ("步骤备注（可选）...", "操作メモ（任意）..."),
            ["Set Target Goal (enter number and press Enter)"] = ("设置目标（输入数字并按 Enter）", "目標を設定（数値を入力して Enter）"),
            ["Open Counter Settings & Step History"] = ("打开计数器设置和步骤历史", "カウンター設定と操作履歴を開く"),
            ["🔔 Reminder Due!"] = ("🔔 提醒已到期！", "🔔 リマインダーの時刻です！"),
            ["Snooze 15m"] = ("稍后 15 分钟", "15分後に再通知"),
            ["Dismiss"] = ("忽略", "閉じる"),

            ["Goal: None"] = ("目标：无", "目標：なし"),
            ["Goal: {0} / {1} ({2:0}%)"] = ("目标：{0} / {1}（{2:0}%）", "目標：{0} / {1}（{2:0}%）"),
            ["Updated {0:HH:mm}"] = ("更新于 {0:HH:mm}", "{0:HH:mm} に更新"),

            ["Counter Settings & History"] = ("计数器设置与历史", "カウンター設定と履歴"),
            ["Title:"] = ("标题：", "タイトル："),
            ["Category Tag:"] = ("类别标签：", "カテゴリタグ："),
            ["Default Step:"] = ("默认步长：", "既定の増減値："),
            ["Target Value (optional):"] = ("目标值（可选）：", "目標値（任意）："),
            ["Global Hotkey (e.g. Ctrl+Alt+Up):"] = ("全局快捷键（例如 Ctrl+Alt+Up）：", "グローバルホットキー（例：Ctrl+Alt+Up）："),
            ["Next Reminder (local yyyy-MM-dd HH:mm):"] = ("下次提醒（本地时间 yyyy-MM-dd HH:mm）：", "次のリマインダー（ローカル yyyy-MM-dd HH:mm）："),
            ["Repeat Every Minutes (optional):"] = ("重复间隔分钟数（可选）：", "繰り返し間隔（分、任意）："),
            ["Sticker Color Theme:"] = ("便签颜色主题：", "付箋のカラーテーマ："),
            ["Target Behavior:"] = ("目标行为：", "目標到達時の動作："),
            ["Auto-Reset Period:"] = ("自动重置周期：", "自動リセット周期："),
            ["Reminder Mode:"] = ("提醒模式：", "リマインダーモード："),
            ["💾 Save Counter Settings"] = ("💾 保存计数器设置", "💾 カウンター設定を保存"),
            ["Enter the reminder as yyyy-MM-dd HH:mm."] = ("请按 yyyy-MM-dd HH:mm 格式输入提醒时间。", "リマインダーを yyyy-MM-dd HH:mm 形式で入力してください。"),
            ["Repeat minutes must be a positive number."] = ("重复分钟数必须为正数。", "繰り返し間隔は正の数で入力してください。"),
            ["Invalid reminder"] = ("提醒无效", "無効なリマインダー"),
            ["Archive Counter"] = ("归档计数器", "カウンターをアーカイブ"),
            ["Unarchive Counter"] = ("取消归档计数器", "カウンターをアーカイブから戻す"),
            ["🗑️ Delete Counter"] = ("🗑️ 删除计数器", "🗑️ カウンターを削除"),
            ["📜 Step-Memo History ({0} entries)"] = ("📜 步骤备注历史（{0} 条）", "📜 操作メモ履歴（{0}件）"),
            ["Edit step memo (saves automatically on focus loss)"] = ("编辑步骤备注（失去焦点时自动保存）", "操作メモを編集（フォーカスが外れると自動保存）"),

            ["⚙️ Application Settings & Local Data Export"] = ("⚙️ 应用设置与本地数据导出", "⚙️ アプリ設定とローカルデータのエクスポート"),
            ["Configure theme (Follow System, Light, Dark), startup mode, and export/backup your local SQLite data."] = ("配置主题（跟随系统、浅色、深色）、启动模式，并导出或备份本地 SQLite 数据。", "テーマ（システムに従う、ライト、ダーク）と起動モードを設定し、ローカル SQLite データをエクスポートまたはバックアップします。"),
            ["Language"] = ("语言", "言語"),
            ["Startup Launch Mode:"] = ("启动模式：", "起動モード："),
            ["Step-Memo Behavior:"] = ("步骤备注行为：", "操作メモの動作："),
            ["Application Theme (Follow System / Light / Dark):"] = ("应用主题（跟随系统 / 浅色 / 深色）：", "アプリのテーマ（システムに従う / ライト / ダーク）："),
            ["Sticky Note Opacity (0.40 - 1.00):"] = ("便签不透明度（0.40 - 1.00）：", "付箋の不透明度（0.40 - 1.00）："),
            ["Local Data Directory Path:"] = ("本地数据目录路径：", "ローカルデータフォルダーのパス："),
            ["Enable System Tray Icon"] = ("启用系统托盘图标", "システムトレイアイコンを有効にする"),
            ["Minimize Dashboard to System Tray on Close"] = ("关闭时将仪表盘最小化到系统托盘", "閉じるときにダッシュボードをシステムトレイへ最小化"),
            ["Enable Global Increment Hotkeys"] = ("启用全局增加快捷键", "グローバル増加ホットキーを有効にする"),
            ["Save Settings"] = ("保存设置", "設定を保存"),
            ["Restart MemoCounter to apply the language change."] = ("请重启 MemoCounter 以应用语言更改。", "言語の変更を適用するには MemoCounter を再起動してください。"),
            ["📦 One-Click Export & SQLite Database Backup"] = ("📦 一键导出与 SQLite 数据库备份", "📦 ワンクリックエクスポートと SQLite データベースのバックアップ"),
            ["📄 Export JSON"] = ("📄 导出 JSON", "📄 JSON をエクスポート"),
            ["📊 Export CSV Logs"] = ("📊 导出 CSV 日志", "📊 CSV ログをエクスポート"),
            ["📝 Export Markdown Notes"] = ("📝 导出 Markdown 笔记", "📝 Markdown メモをエクスポート"),
            ["🗄️ Backup SQLite Database"] = ("🗄️ 备份 SQLite 数据库", "🗄️ SQLite データベースをバックアップ"),
            ["Settings saved to {0}"] = ("设置已保存到 {0}", "設定を {0} に保存しました"),
            ["Exported JSON to {0}"] = ("JSON 已导出到 {0}", "JSON を {0} にエクスポートしました"),
            ["Exported CSV to {0}"] = ("CSV 已导出到 {0}", "CSV を {0} にエクスポートしました"),
            ["Exported Markdown to {0}"] = ("Markdown 已导出到 {0}", "Markdown を {0} にエクスポートしました"),
            ["Database backup created at {0}"] = ("数据库备份已创建于 {0}", "データベースのバックアップを {0} に作成しました"),

            ["Reminder: {0}"] = ("提醒：{0}", "リマインダー：{0}"),
            ["Current count: {0}"] = ("当前计数：{0}", "現在のカウント：{0}"),
            ["Previous count: {0} · Current count: {1}"] = ("之前的计数：{0} · 当前计数：{1}", "以前のカウント：{0} · 現在のカウント：{1}"),
            ["Auto-Reset: {0}"] = ("自动重置：{0}", "自動リセット：{0}"),

            ["DashboardAndStickies"] = ("仪表盘和便签", "ダッシュボードと付箋"),
            ["StickiesOnly"] = ("仅便签", "付箋のみ"),
            ["SystemTrayMinimized"] = ("最小化到系统托盘", "システムトレイに最小化"),
            ["InstantWithInlineMemo"] = ("立即计数并显示行内备注", "すぐに反映してインラインメモを表示"),
            ["PromptBeforeIncrement"] = ("计数前提示输入备注", "増減前にメモを入力"),
            ["NoStepMemoByDefault"] = ("默认不使用步骤备注", "既定では操作メモを使わない"),
            ["Follow System"] = ("跟随系统", "システムに従う"),
            ["Light"] = ("浅色", "ライト"),
            ["Dark"] = ("深色", "ダーク"),
            ["Yellow"] = ("黄色", "イエロー"),
            ["Mint"] = ("薄荷绿", "ミント"),
            ["Sky"] = ("天蓝", "スカイ"),
            ["Lavender"] = ("薰衣草紫", "ラベンダー"),
            ["Coral"] = ("珊瑚色", "コーラル"),
            ["Charcoal"] = ("炭灰色", "チャコール"),
            ["SystemMica"] = ("系统云母", "システム Mica"),
            ["None"] = ("无", "なし"),
            ["Daily"] = ("每天", "毎日"),
            ["Weekly"] = ("每周", "毎週"),
            ["Monthly"] = ("每月", "毎月"),
            ["GoalCelebrate"] = ("达成目标时庆祝", "目標達成を祝う"),
            ["LimitWarning"] = ("达到上限时警告", "上限到達時に警告"),
            ["VisualBadgeOnly"] = ("仅视觉徽标", "バッジのみ"),
            ["WindowsToast"] = ("Windows 通知", "Windows トースト通知"),
            ["Both"] = ("两者", "両方"),
            ["ManualSet"] = ("手动设置", "手動設定"),
            ["ManualReset"] = ("手动重置", "手動リセット"),
            ["ScheduledAutoReset"] = ("定时自动重置", "スケジュール自動リセット")
        };

    internal static AppLanguage ResolveLanguage(AppLanguage language, CultureInfo systemCulture)
    {
        if (language != AppLanguage.FollowSystem)
        {
            return language;
        }

        return systemCulture.TwoLetterISOLanguageName switch
        {
            "zh" => AppLanguage.SimplifiedChinese,
            "ja" => AppLanguage.Japanese,
            _ => AppLanguage.English
        };
    }

    internal static string Translate(AppLanguage language, string english)
    {
        if (!Translations.TryGetValue(english, out var translation))
        {
            return english;
        }

        return language switch
        {
            AppLanguage.SimplifiedChinese => translation.Chinese,
            AppLanguage.Japanese => translation.Japanese,
            _ => english
        };
    }
}
