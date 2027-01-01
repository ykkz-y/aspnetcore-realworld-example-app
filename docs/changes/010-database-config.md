# 010 DB の種類と接続先を環境変数で指定できるようにする

## 目的
`docker-compose.yml` が渡している環境変数を効くようにする。

## 変更前
SQLite の `realworld.db` に固定されていて、環境変数を指定しても変わらない。

## 変更後
- `ASPNETCORE_Conduit_DatabaseProvider` と `ASPNETCORE_Conduit_ConnectionString` を読む。
- 未指定や空文字なら、これまでどおり SQLite の `realworld.db`。
- `sqlserver` で接続文字列がなければ、起動時にエラーにする。
- 登録処理を `Program.cs` から `AddConduitDbContext` に移し、テストできるようにした。

## 確認したこと
`DatabaseConfigTests` を追加し、全39件が成功する。SQLite の接続先の変更は一時サーバーで確かめた。SQL Server への実際の接続は確かめていない。

## 学んだこと
- ASP.NET Core は、`ASPNETCORE_` で始まる環境変数を、接頭辞を外した名前でも読む。
- `docker-compose.yml` の `${変数}` は、未設定だと空文字になる。「未指定」と同じに扱う必要がある。
