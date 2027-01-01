# 017 ブックマーク

## 目的
後で読みたい記事を、他の人に知られずに保存できるようにする。

## 変更前
お気に入りしかなく、件数に数えられ、`favorited` の絞り込みで他の人にも分かる。

## 変更後
- `ArticleBookmarks` テーブルを追加した（マイグレーション `AddBookmarks`）。
- `POST`、`DELETE /api/articles/{slug}/bookmark` で追加と解除、`GET /api/articles/bookmarks` で一覧。
- 本人にしか見えない。`bookmarked` は `true` のときだけ返す。
- `bookmarks` を slug の予約語に加えた。

## 確認したこと
`BookmarkTests` を追加し、全54件が成功する。前の版で作った SQLite の DB を開き、記事が残ったままブックマークを使えることを確かめた。

## 学んだこと
- マイグレーションがあると、テーブルを足しても既存のデータは残る。
- 公開範囲の条件（下書き）は、新しい一覧を作るたびに忘れずに掛ける。
