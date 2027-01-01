# 引継ぎ

次に作業する Claude に向けた文書。改修の手順は `docs/rules.md`、今の仕様は `docs/design.md`、改修ごとの記録は `docs/changes/` にある。

## 今の状態

- 改修 001〜020 を `study` に取り込み、push 済み。次の番号は 021
- CI は成功している(結合テスト69件、Hurl と Bruno、本家の最新仕様の Hurl)
- `docs/design.md` の「分かっている問題」に記録しているものはない

## 残っていること: SQL Server での動作確認

018 の重複対策(一意インデックスと、競合したときのやり直し)を、SQL Server で動かしていない。SQLite は要求を1件ずつ処理するため、競合が自然には起きない。実際に起きうるのは SQL Server なので、そこで確かめる。

確かめてあるのは、SQLite で競合の順序を作ったテスト(`ConcurrencyTests`)と、SQL Server 用の作成 SQL に一意インデックスが含まれることだけ。

### 準備

- SQL Server を起動する。開発用の PC に SQL Server Express が入っているが、ふだんは停止している。サービスの起動はユーザーに頼む
- 空の DB 名を指定して、アプリを起動する。DB は起動時に `EnsureCreated` で作られる。接続文字列は環境に合わせて直す(次の例は試していない)

  ```sh
  ASPNETCORE_Conduit_DatabaseProvider=sqlserver
  ASPNETCORE_Conduit_ConnectionString="Server=localhost\SQLEXPRESS;Database=ConduitRace;Trusted_Connection=True;TrustServerCertificate=True"
  ```

### 試すこと

次の要求を、それぞれ20件ほど同時に送り、数回繰り返す。

| 要求 | 期待する結果 |
|---|---|
| 同じユーザー名、または同じメールで登録 | 1件だけ 201、残りは 409 |
| 同じ題名の記事を投稿 | すべて 201 で、slug が重複しない |
| 同じ新しいタグを付けて投稿 | すべて 201 で、タグは1つ |
| 同じ記事へのお気に入り、ブックマーク、同じ人のフォロー | すべて 200 |
| 上の3つの解除 | すべて 200 |

- 比べるために、対策前のコミット `04e563f` でも、別の DB 名で同じことを試す。重複か 500 が起きれば、問題を再現できたことになる
- 500 が出たら、ログで例外の種類を見る。次の2つは起きるおそれがある
  - デッドロック(SqlException 1205): やり直しの対象に入れていない
  - やり直しの上限(10回)を使い切る: 同じ題名の投稿が集中すると起きやすい。回数は `DBContextTransactionPipelineBehavior` の `MaxAttempts`
- 終わったら、試験用の DB を消し、結果を `docs/changes/` に書いて、この節を消す

## 気をつけること

- 競合するとハンドラを最初からやり直すため、ハンドラに DB 以外の副作用(メール送信など)を入れない
- InMemory DB は、外部キー、一意制約、トランザクションを確かめない。これらに関わるテストは `SqliteFixture` を使う
- 応答に項目を増やすと、本家の最新仕様のテストが失敗することがある。このテストは push では動かないので、GitHub Actions の「RealWorld API Tests」を `study` で手動実行する
