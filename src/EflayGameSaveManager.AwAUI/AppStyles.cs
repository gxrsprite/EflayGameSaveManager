namespace EflayGameSaveManager.AwAUI;

internal static class AppStyles
{
    public const string Css = """
        .app-shell {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            background-color: #f5f7fa;
            color: #1b2a3a;
            padding: 18px;
            gap: 16px;
            font-size: 13px;
        }

        .panel-card {
            display: flex;
            flex-direction: column;
            background-color: #ffffff;
            border: 1px solid #d7dee8;
            border-radius: 16px;
            padding: 16px;
            gap: 12px;
        }

        .header-row {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: space-between;
            gap: 12px;
            flex-wrap: wrap;
        }

        .header-title-block {
            display: flex;
            flex-direction: column;
            gap: 4px;
            flex: 1;
            min-width: 220px;
        }

        .app-title {
            font-size: 24px;
            font-weight: 700;
            color: #1b2a3a;
        }

        .status-text {
            font-size: 12px;
            color: #5f7288;
        }

        .status-text.error {
            color: #b91c1c;
            font-weight: 600;
        }

        .header-actions {
            display: flex;
            flex-direction: row;
            align-items: center;
            flex-wrap: wrap;
            gap: 8px;
        }

        .info-box {
            display: flex;
            flex-direction: column;
            gap: 5px;
            padding: 12px 14px;
            background-color: #f8fafc;
            border: 1px solid #e2e8f0;
            border-radius: 12px;
            font-size: 12px;
            color: #394b5a;
        }

        .main-columns {
            display: flex;
            flex-direction: row;
            flex: 1;
            min-height: 0;
            gap: 16px;
        }

        .left-panel {
            display: flex;
            flex-direction: column;
            width: 316px;
            min-width: 280px;
            background-color: #ffffff;
            border: 1px solid #d7dee8;
            border-radius: 16px;
            padding: 14px;
            gap: 12px;
            min-height: 0;
        }

        .nav-grid {
            display: flex;
            flex-direction: row;
            gap: 6px;
        }

        .nav-btn {
            flex: 1;
            display: flex;
            align-items: center;
            justify-content: center;
            padding: 9px 4px;
            border-radius: 10px;
            font-size: 12px;
            font-weight: 600;
            cursor: pointer;
            border: 2px solid transparent;
        }

        .nav-btn.games {
            background-color: #dfeafe;
            color: #234d91;
        }

        .nav-btn.favorites {
            background-color: #fff0c7;
            color: #855500;
        }

        .nav-btn.add {
            background-color: #ddf4e6;
            color: #17623f;
        }

        .nav-btn.settings {
            background-color: #ece6f8;
            color: #614399;
        }

        .nav-btn.active {
            border-color: #1b2a3a;
        }

        .left-scroll {
            flex: 1;
            min-height: 0;
            overflow-y: auto;
        }

        .game-list {
            display: flex;
            flex-direction: column;
            gap: 8px;
        }

        .game-card {
            display: flex;
            flex-direction: column;
            gap: 4px;
            padding: 11px 12px;
            background-color: #f8fafc;
            border: 1px solid #e2e8f0;
            border-radius: 12px;
            cursor: pointer;
        }

        .game-card:hover {
            background-color: #eef4ff;
        }

        .game-card.selected {
            background-color: #dfeafe;
            border-color: #60a5fa;
        }

        .game-card-top {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: space-between;
            gap: 8px;
        }

        .game-card-name {
            font-weight: 600;
            color: #1b2a3a;
            font-size: 13px;
            flex: 1;
        }

        .star-text {
            color: #b7791f;
            font-weight: 700;
        }

        .muted {
            color: #5f7288;
            font-size: 12px;
        }

        .hint-small {
            color: #8a9aab;
            font-size: 11px;
        }

        .right-panel {
            display: flex;
            flex-direction: column;
            flex: 1;
            min-width: 0;
            min-height: 0;
            background-color: #ffffff;
            border: 1px solid #d7dee8;
            border-radius: 16px;
            padding: 18px;
        }

        .right-scroll {
            flex: 1;
            min-height: 0;
            overflow-y: auto;
        }

        .detail-stack {
            display: flex;
            flex-direction: column;
            gap: 14px;
            padding-right: 4px;
        }

        .page-title {
            font-size: 22px;
            font-weight: 700;
            color: #1b2a3a;
        }

        .section-title {
            font-size: 14px;
            font-weight: 700;
            color: #1b2a3a;
        }

        .sub-card {
            display: flex;
            flex-direction: column;
            gap: 10px;
            padding: 12px 14px;
            border-radius: 12px;
            background-color: #f8fafc;
            border: 1px solid #e2e8f0;
        }

        .sub-card.indigo {
            background-color: #f7f8ff;
            border-color: #c9d1f4;
        }

        .sub-card.sky {
            background-color: #f5fbff;
            border-color: #b9d7ea;
        }

        .sub-card.amber {
            background-color: #fffdf5;
            border-color: #e8d9a8;
        }

        .sub-card.mint {
            background-color: #f5fff5;
            border-color: #b9d7b9;
        }

        .row-between {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: space-between;
            gap: 10px;
            flex-wrap: wrap;
        }

        .row-wrap {
            display: flex;
            flex-direction: row;
            align-items: center;
            flex-wrap: wrap;
            gap: 8px;
        }

        .row-line {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 8px;
        }

        .two-col {
            display: flex;
            flex-direction: row;
            gap: 14px;
        }

        .col-half {
            flex: 1;
            min-width: 0;
        }

        .flex-1 {
            flex: 1;
            min-width: 0;
        }

        .label-fixed {
            width: 150px;
            min-width: 150px;
            color: #394b5a;
            font-size: 12px;
            font-weight: 600;
        }

        .label-short {
            width: 96px;
            min-width: 96px;
            color: #394b5a;
            font-size: 12px;
            font-weight: 600;
        }

        .category-input {
            width: 150px;
            min-width: 130px;
        }

        .backup-list-box {
            display: flex;
            flex-direction: column;
            gap: 8px;
            max-height: 220px;
            overflow-y: auto;
        }

        .backup-item {
            display: flex;
            flex-direction: column;
            gap: 4px;
            padding: 10px 12px;
            background-color: #ffffff;
            border: 1px solid #d7dee8;
            border-radius: 10px;
            cursor: pointer;
        }

        .backup-item:hover {
            background-color: #f8fafc;
        }

        .backup-item.selected {
            border-color: #2563eb;
            background-color: #eff6ff;
        }

        .head-badge {
            color: #18794e;
            font-weight: 600;
            font-size: 12px;
        }

        .unit-box {
            display: flex;
            flex-direction: column;
            gap: 6px;
            padding: 10px 12px;
            background-color: #ffffff;
            border: 1px solid #e5e7eb;
            border-radius: 10px;
        }
        """;
}
