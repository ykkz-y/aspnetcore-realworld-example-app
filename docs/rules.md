# 改修のルール

勉強のために、何をなぜ変えたかを後から追えるようにします。

コードは AI（Claude Code）が書きます。人は方針を決め、差分と改修の記録を読んで理解します。コミットメッセージと `docs/` の文書は日本語で書きます。

## ブランチ

| ブランチ | 役割 |
|---|---|
| `master` | 本家と同じ状態に保つ。直接変更しない |
| `study` | 自分の改修を積み上げる基準 |
| `feature/<内容>`、`fix/<内容>` | `study` から作る作業用。1つの改修につき1本 |

## 改修の手順

1. `docs/changes/NNN-内容.md` を作り、目的と、設計のどこが変わるかを先に書く。
2. `study` から作業用ブランチを作る。
3. テストを追加し、実装する。
4. テーブルや列を変えたときは、マイグレーションを追加する（`dotnet ef migrations add <名前> --project src/Conduit --output-dir Infrastructure/Migrations`）。データが消える操作がないか、生成されたコードを読む。
5. [design.md](design.md) を直す。コードと同じコミットに入れる。
6. テストがすべて通ることを確かめる。
7. 改修の記録に、結果と学んだことを書き足す。
8. `study` へ `git merge --no-ff` で取り込む。

## 改修の記録の書式

```markdown
# NNN 題名

## 目的
## 変更前
## 変更後
## 確認したこと
## 学んだこと
```

## 変化の見方

改修を始める前の状態には、タグ `baseline` を付けます。

```sh
git diff baseline..study -- docs/design.md   # 設計がどう変わったか
git diff baseline..study -- src tests        # コードがどう変わったか
git log --first-parent --oneline baseline..study   # 改修の一覧
```
