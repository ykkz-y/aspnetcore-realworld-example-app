# 設計書

この文書は、今のコードがどう動くかを書いたものです。コードを変えたら、同じコミットでこの文書も直します。直し方は [rules.md](rules.md) を参照してください。

## 1. 概要

ブログサービス「Conduit」のバックエンド API です。[RealWorld](https://github.com/realworld-apps/realworld) の仕様に沿っていて、画面はありません。

| 項目 | 内容 |
|---|---|
| 実行環境 | .NET 10 / ASP.NET Core |
| DB | 既定は SQLite（`realworld.db`）。SQL Server も指定可（下の「DB の指定」）。SQLite は起動時にマイグレーションで作成・更新する。SQL Server は `EnsureCreated` で作成するだけで、更新しない |
| DB アクセス | Entity Framework Core |
| 処理の振り分け | Mediator（ソース生成） |
| 入力チェック | FluentValidation |
| 詰め替え | Mapperly |
| 認証 | JWT（HMAC-SHA256） |
| ログ | Serilog（コンソール） |
| API 仕様の画面 | Swagger（`/swagger`） |

### DB の指定

| 環境変数 | 内容 | 省略時 |
|---|---|---|
| `ASPNETCORE_Conduit_DatabaseProvider` | `sqlite` か `sqlserver` | `sqlite` |
| `ASPNETCORE_Conduit_ConnectionString` | 接続文字列 | `Filename=realworld.db`（`sqlserver` では指定が必須） |

空文字は省略と同じです。

## 2. 構成

```
src/Conduit/
  Program.cs             起動処理（DB、MVC、ミドルウェア）
  ServicesExtensions.cs  DI の登録、JWT の設定、ログの設定
  Domain/                テーブルに対応するクラス
  Features/<機能>/       機能ごとの Controller、処理、入力チェック
  Infrastructure/        DbContext、認証、エラー処理などの共通部品
tests/Conduit.IntegrationTests/  結合テスト（InMemory DB と SQLite）
build/                   ビルド用の C# プロジェクト
```

1つの操作は、原則として1ファイルです。`Features/Articles/Create.cs` の中に、入力の型、入力チェック、処理がまとまっています。

## 3. リクエストの流れ

```mermaid
flowchart TD
    A[HTTP リクエスト] --> B[ErrorHandlingMiddleware<br>例外を JSON のエラーにする]
    B --> C[CORS と認証]
    C --> D[ValidatorActionFilter<br>型の変換に失敗したら 422]
    D --> E[Controller]
    E --> F[ValidationPipelineBehavior<br>FluentValidation]
    F --> G[DBContextTransactionPipelineBehavior<br>トランザクション]
    G --> H[Handler]
    H --> I[(SQLite)]
```

- すべての URL の先頭に `/api` が付きます（設定 `ApiPrefix` で変更可能）。
- トランザクションは、読み取りだけの操作にもかかります。SQLite では `BEGIN IMMEDIATE` になり、要求は1件ずつ処理されます。SQL Server では `ReadCommitted` です。
- 同時の要求と競合したとき（一意制約の違反、または消す行がすでにない）は、ロールバックして Handler を最初からやり直します。最大10回で、それでも競合すれば 500 です。やり直すため、Handler では DB 以外への副作用（メール送信など）を起こさないでください。

## 4. データ

```mermaid
erDiagram
    Person ||--o{ Article : "書く"
    Person ||--o{ Comment : "書く"
    Article ||--o{ Comment : "持つ"
    Article ||--o{ ArticleTag : ""
    Tag ||--o{ ArticleTag : ""
    Article ||--o{ ArticleFavorite : ""
    Person ||--o{ ArticleFavorite : ""
    Article ||--o{ ArticleBookmark : ""
    Person ||--o{ ArticleBookmark : ""
    Person ||--o{ FollowedPeople : "Observer（フォローする側）"
    Person ||--o{ FollowedPeople : "Target（される側）"
```

| テーブル | 主キー | 主な列 |
|---|---|---|
| Persons | PersonId | Username, Email, Bio, Image, Hash, Salt |
| Articles | ArticleId | Slug, Title, Description, Body, IsDraft, Author, CreatedAt, UpdatedAt, PublishedAt |
| Comments | CommentId | Body, AuthorId, ArticleId, CreatedAt, UpdatedAt |
| Tags | TagId（タグ名そのもの） | |
| ArticleTags | ArticleId + TagId | |
| ArticleFavorites | ArticleId + PersonId | |
| ArticleBookmarks | ArticleId + PersonId | CreatedAt |
| FollowedPeople | ObserverId + TargetId | |

- Username、Email、Slug には、それぞれ一意インデックスがあります。`null` は重複とみなしません。
- SQL Server では、一意インデックスのある列は450文字までです。一意インデックスを導入する前に作った SQL Server の DB には付かないため、作り直すか、手で追加します。
- `FollowedPeople` から `Persons` への参照は、連鎖削除しません（Restrict）。
- 日時は UTC で保存します。
- 一意インデックスを導入する前の SQLite の DB に重複があると、起動時のマイグレーションが `UNIQUE constraint failed: Persons.Email` のようなエラーで止まります。データは変わりません。次の SQL で重複を探し、手で直してから起動し直します（`Username` と、`Articles` の `Slug` も同じ）。

  ```sql
  SELECT PersonId, Username, Email FROM Persons
  WHERE Email IN (SELECT Email FROM Persons GROUP BY Email HAVING COUNT(*) > 1);
  ```

- `Person.Followers` は「この人がフォローしている行」、`Person.Following` は「この人をフォローしている行」で、名前と中身が逆です。

## 5. API 一覧

認証の「要」は、ヘッダー `Authorization: Token <JWT>`（`Bearer` も可）が必要です。

| メソッドと URL | 認証 | 内容 | 成功 | 実装 |
|---|---|---|---|---|
| POST /api/users | 不要 | ユーザー登録 | 201 | Users/Create |
| POST /api/users/login | 不要 | ログイン | 200 | Users/Login |
| GET /api/user | 要 | 自分の情報 | 200 | Users/Details |
| PUT /api/user | 要 | 自分の情報の変更 | 200 | Users/Edit |
| GET /api/profiles/{username} | 不要 | プロフィール | 200 | Profiles/Details |
| POST /api/profiles/{username}/follow | 要 | フォロー | 200 | Followers/Add |
| DELETE /api/profiles/{username}/follow | 要 | フォロー解除 | 200 | Followers/Delete |
| GET /api/articles | 不要 | 記事一覧 | 200 | Articles/List |
| GET /api/articles/feed | 要 | フォロー中の人の記事 | 200 | Articles/List |
| GET /api/articles/drafts | 要 | 自分の下書き一覧 | 200 | Articles/List |
| GET /api/articles/bookmarks | 要 | 自分のブックマーク一覧 | 200 | Articles/List |
| GET /api/articles/{slug} | 不要 | 記事詳細 | 200 | Articles/Details |
| POST /api/articles | 要 | 記事投稿 | 201 | Articles/Create |
| PUT /api/articles/{slug} | 要（著者のみ） | 記事編集 | 200 | Articles/Edit |
| DELETE /api/articles/{slug} | 要（著者のみ） | 記事削除 | 204 | Articles/Delete |
| POST /api/articles/{slug}/favorite | 要 | お気に入り登録 | 200 | Favorites/Add |
| DELETE /api/articles/{slug}/favorite | 要 | お気に入り解除 | 200 | Favorites/Delete |
| POST /api/articles/{slug}/bookmark | 要 | ブックマーク追加 | 200 | Bookmarks/Set |
| DELETE /api/articles/{slug}/bookmark | 要 | ブックマーク解除 | 200 | Bookmarks/Set |
| GET /api/articles/{slug}/comments | 不要 | コメント一覧 | 200 | Comments/List |
| POST /api/articles/{slug}/comments | 要 | コメント投稿 | 201 | Comments/Create |
| DELETE /api/articles/{slug}/comments/{id} | 要（投稿者のみ） | コメント削除 | 204 | Comments/Delete |
| GET /api/tags | 不要 | タグ一覧（名前順） | 200 | Tags/List |

## 6. 機能ごとの仕様

### ユーザー

- 登録: ユーザー名、メール、パスワード（8文字以上）が必須です。メールの形式が不正なら 422 です（`@` の前後に文字があるかだけを確かめます）。変更でも同じです。ユーザー名かメールが使用済みなら 409 です。
- ログイン: メールとパスワードで認証します。メールの形式が不正なら 422、認証の失敗は 401 です。
- 変更: リクエストにない項目は変えません。`bio` と `image` は、空文字か `null` で消去します。
- 登録、ログイン、取得、変更のたびに、新しいトークンを返します。

### 記事

- 投稿: `title`、`description`、`body` が必須です。タグは任意で、未登録のタグはその場で作ります。同じタグを2回書いても1つとして扱います。編集でも同じです。
- slug: 題名を小文字にし、文字（日本語なども含む）・数字・空白・ハイフン以外を除き、45文字に切って、空白をハイフンにします。何も残らなければ `article` にします。重複したら `-1`、`-2` を付けます。`feed`、`drafts`、`bookmarks` は固定の URL と重なるため、重複と同じに扱います。
- 一覧: 公開日時の新しい順（下書き一覧は作成日時の新しい順）で、既定は20件です。`tag`、`author`、`favorited`、`limit`、`offset` で絞れます。本文は含みません。`articlesCount` は、絞り込み後の全件数です。
- 記事の応答にコメントは含みません。コメントはコメント一覧の API で取得します。
- 編集: リクエストにない項目は変えません。`tagList` は、省略なら維持、`[]` なら全削除、`null` なら 422 です。題名を変えると slug も変わります。
- 削除: 著者以外は 403 です。
- 下書き: 投稿か編集で `draft: true` にすると下書きになり、`false` にすると公開します。下書きは著者だけが扱え、他の人には詳細、編集、削除、コメント、お気に入りのどれも 404 です。記事一覧とフィードには出ません。下書きだけで使うタグは、タグ一覧に出ません。応答の `draft` は下書きのときだけ返します。公開日時は最初に公開した時に記録し、下書きに戻して再公開しても変えません。応答の `publishedAt` は、作成日時と異なる場合（下書きを経て公開した記事）だけ返します。
- `favorited`: リクエストしたユーザーがお気に入りにしていれば `true` です。未ログインなら常に `false` です。`favoritesCount` は全員の件数です。
- `author.following`: リクエストしたユーザーが著者（コメントなら投稿者）をフォローしていれば `true` です。未ログインなら常に `false` です。

### ブックマーク

- 本人にしか見えません。件数はなく、応答の `bookmarked` は `true` のときだけ返します。
- 一覧は、追加した新しい順です。
- 下書きに戻った記事は、著者以外の一覧には出ません。ブックマークは残り、再公開するとまた出ます。

### コメント、お気に入り、フォロー

- お気に入りとフォローは、同じ操作を繰り返してもエラーになりません。
- コメントは、投稿者だけが削除できます。記事の著者でも、他人のコメントは消せません。

## 7. 認証とセキュリティ

| 項目 | 内容 |
|---|---|
| トークン | JWT。`sub` にユーザー名を入れる |
| 有効期限 | 24時間。更新と失効の仕組みはないため、パスワードを変えても発行済みのトークンは期限まで使える |
| 署名鍵 | 環境変数 `ASPNETCORE_Conduit_JwtSigningKey`（32バイト以上）。未指定なら起動のたびにランダムに作るため、再起動でトークンが無効になる |
| パスワード | PBKDF2-HMAC-SHA512（210,000回、ソルト付き）。先頭1バイトは方式の版。旧方式（HMAC-SHA512 を1回）のハッシュは、ログイン成功時に置き換える |
| CORS | すべて許可 |

## 8. エラー応答

形式は `{"errors": {"項目名": ["理由"]}}` です。

| コード | 場面 |
|---|---|
| 401 | トークンがない・無効、ログイン失敗 |
| 403 | 他人の記事やコメントの操作 |
| 404 | 対象がない |
| 409 | ユーザー名やメールの重複 |
| 422 | 入力チェックの失敗 |
| 500 | 想定外の例外（`errors` は文字列） |

## 9. テストと CI

- 結合テストは67件です。多くは InMemory DB を使うため、SQL やトランザクションの動きは確かめていません。同時の要求とマイグレーションは SQLite で確かめます。SQL Server を使うテストはありません。
- GitHub Actions で、ビルドとテスト、RealWorld 公式の API テスト（Hurl と Bruno）を実行します。Hurl のジョブは `ubuntu-24.04` に固定しています。

## 10. 分かっている問題

- 投稿か編集で、`tagList` の中に `null` を書く（`[null]`）と 500 になります。
