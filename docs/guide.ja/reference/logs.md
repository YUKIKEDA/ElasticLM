---
sidebar_position: 5
---

# ログ

このページには、ElasticLM のログに何が入るかを載せる。対象は次のログだ。

- `elm-server` と `elm-service` の署名付きの利用ログ
- `elm-server` の署名付きの借用の記録
- `elm-service` のハッシュでつながった監査ログ
- 両方のプログラムの運用ログ。これには署名がない。最初に載せる。

それぞれのログについて、ファイル、ファイルの行とデータベースの行の形式、すべてのイベントとアクション、ログの検証方法を示す。

読者は、これらのログを読む、保管する、引き渡す管理者と、ログの改ざんを調べる人だ。署名が何を防ぎ、何を防がないかは、[セキュリティモデル](../explanation/security-model.md)で説明している。

## 運用ログ

`elm-server` と `elm-service` は、動いているあいだ、自分の処理についてのメッセージを .NET のコンソールロガーで標準出力に書く。

- このログには署名がない。
- プログラムはこのログをファイルに残さない。残すには、プログラムを起動するサービスマネージャーやコンテナランタイムなどで、標準出力を記録する。
- Windows サービスとして動く `elm-server` は、代わりに Windows のイベントログに書く（[Windows サービスとしての `elm-server`](#windows-サービスとしての-elm-server)）。

各メッセージは 2 行からなる。1 行目はレベル（`dbug`、`info`、`warn`、`fail`、`crit` のいずれか）、カテゴリ、イベント番号で、2 行目は字下げしたメッセージだ。たとえば次のようになる。

```text
info: elm-server[2]
      server.stopped: 0 leases were not returned
```

| カテゴリ | メッセージ |
| --- | --- |
| `elm-server` | サーバー自身の処理。起動と停止、リース、クローン、拒否したプルーフ、読めなかったリクエストの本文、管理リクエスト、ライセンスの読み直しと更新、利用ログと借用の記録の問題。すべてのメッセージは [`elm-server` と `elm-service` のメッセージ](#elm-server-と-elm-service-のメッセージ)に載せる。 |
| `elm-service` | サービス自身の処理。起動と停止、データベース、署名鍵の鍵証明書、利用ログ、管理画面のサインイン、トライアル、拒否したプルーフ、読めなかったリクエストの本文。すべてのメッセージは [`elm-server` と `elm-service` のメッセージ](#elm-server-と-elm-service-のメッセージ)に載せる。 |
| `Microsoft.Hosting.Lifetime` | Web ホストの起動と停止。待ち受けるアドレスとソケットのファイルのそれぞれ（`Now listening on: …`）、`Application started. Press Ctrl+C to shut down.`、ホスティング環境、コンテンツのルートのパス、`Application is shutting down...`。 |
| `Microsoft.Extensions.Hosting.Internal.Host` | プログラムが待ち受けられないときのエラー `Hosting failed to start` と、その例外。 |
| `Microsoft.AspNetCore.Routing.EndpointMiddleware` | エンドポイントに届いたリクエストごとに、そのメソッドとルートのパターンを、処理の前とあとに書く。たとえば `Executing endpoint 'HTTP: GET /v1/nonce'` と `Executed endpoint 'HTTP: GET /v1/nonce'` だ。パスの中の値は、`HTTP: DELETE /admin/v1/leases/{id}` の `{id}` のように、プレースホルダーのまま書く。 |
| `Microsoft.AspNetCore.Server.Kestrel` | リクエストがプログラムの中で失敗したときのエラー `An unhandled exception was thrown by the application.`。接続とリクエストの ID と、例外を添える。このエラーを書かない場合は、[書かないエントリー](#書かないエントリー)に載せる。 |
| `Microsoft.AspNetCore.DataProtection.KeyManagement.XmlKeyManager` | 管理画面のサインインを使う `elm-service` だけ。サインイン用の鍵を作る起動で、`Creating key {…} …` と、警告 `No XML encryptor configured. Key {…} may be persisted to storage in unencrypted form.` を書く。[OIDC でサインインする](../how-to/sign-in-with-oidc.md)で説明しているとおり、サービスはこの鍵を保存する前に自分で暗号化する。 |

### ログのレベル

レベルの既定は `Information` だ。変えるには、環境変数 `Logging__LogLevel__Default` に `Trace`、`Debug`、`Information`、`Warning`、`Error`、`Critical`、`None` のどれかを設定する。たとえば `Logging__LogLevel__Default=Warning` にすると、警告とエラーだけを書く。

既定のレベルでは、リクエストのパス、クエリ文字列、ヘッダーを含むエントリーはない。`Debug` では、さらに 2 つのカテゴリがリクエストを引用する。

- `Microsoft.AspNetCore.Routing.Matching.DfaMatcher` は、`No candidates found for the request path '…'` のように、リクエストごとにパスを書く。
- `Microsoft.AspNetCore.Server.Kestrel.BadRequests` は、`Invalid request line: '…'` や `Invalid request header: '…'` のように、Kestrel が拒否したリクエストの部分を書く。制御文字は `\x0D` のように書く。

### `elm-server` と `elm-service` のメッセージ

`elm-server` のメッセージ:

- 起動と停止。起動では、ポート、公開 URL、鍵 ID、サーバーライセンス ID、リースの再登録の期間の終わりを示す。
- リースの取得、返却、再登録のそれぞれ。
- 見つかったクローン。
- 拒否したリクエストのプルーフと、失敗した確認:

  ```text
  A request proof was refused (<route>): <reason>
  ```

  - ルートは、`POST /v1/leases/{id}/renew` のようなメソッドとルートのパターン。
  - 理由は、`The request proof is for another body.` のようなサーバー自身の文。
  - クライアントへのレスポンスには、どの確認で失敗したかは書かれない。
- リースのルートへのリクエストで、チャンクが不正か、本文が届くのが遅すぎたために、本文を読めなかったもの:

  ```text
  A device request (<route>) could not be read (<status>); the connection was closed.
  ```

  - `<status>` は、チャンクが不正なら `400`、本文が届くのが遅すぎたなら `408`。
  - そのあと接続を閉じ、クライアントにはレスポンスが返らない。
- 管理リクエスト。
- ライセンスの読み直しと、ライセンスの更新の失敗。
- 借用の記録に書けなかった新しいサーバーライセンス。次のエラーを、その例外とともに書く。読み直しを頼んだときも、自動の更新のときも書く。

  ```text
  The borrow record cannot record the new server license; the old license stays.
  ```

- 書き込めない利用ログと、起動時にチェーンを続けられなかった利用ログ。
- 利用ログのファイルや借用の記録の名前を持つが、実在する日時を表していないファイル。
- 書き込めない借用の記録。
- 借用の記録の退避。
- 起動時に消した、書きかけの借用の記録のファイル。
- サーバーが 30 日間の早期返却の上限に達したこと:

  ```text
  The server reached its limit of <N> early returns in 30 days; early returns are refused at least until <time>.
  ```

  - `<time>` は UTC で、秒のあとに 7 桁の小数部とオフセット `+00:00` が付く。たとえば `2026-12-14T09:30:00.0000000+00:00` だ。
  - 最初に拒否したときに書き、その後は前の警告から 30 日以上たって最初に拒否したときに書く。
  - サーバーは前の警告の時刻をメモリーにだけ持つ。そのため、上限に達したまま再起動すると、再起動のあとの最初の拒否でもう一度書く。
- 片付けの処理の失敗。

`elm-service` のメッセージ:

- 起動と停止。起動では、アドレス、データベース、署名鍵と、その証明書の期限を示す。
- 適用したデータベースのスキーマのバージョン。
- 30 日以内に期限が切れる署名鍵の鍵証明書。
- 利用ログの場所。
- 削除した監査ログの行と管理画面のセッション。
- 定期的な処理とデータベースへのリクエストの失敗。
- 署名できなかったライセンスファイルやリース。
- 書き込めない利用ログと、起動時にチェーンを続けられなかった利用ログ。
- 利用ログのファイルの名前を持つが、実在する日時を表していないファイル。
- 管理画面のサインインに使う鍵を作ったこと、または作らなかったこと。
- 長くサインインしていない管理者の API キーを拒否したこと。
- 製品が 24 時間のトライアルの上限に達したこと。次の警告を書く（イベント 22）。

  ```text
  The product <code> (<product ID>) reached its limit of <N> trials in 24 hours; new trials are refused at least until <time>.
  ```

  - 時刻は UTC で、`MM/dd/yyyy HH:mm:ss +00:00` の形。
  - ノードごとに、最初に断ったときと、そのノードがその製品について前に警告してから 24 時間たったときに書く。
  - そのため、その 24 時間のうちに製品がもう一度上限に達しても書かず、書いた時刻を過ぎても断られ続けることがある。
- 拒否した管理画面のサインインと、接続できない ID プロバイダー（どちらも警告。[管理画面のサインインの失敗](#管理画面のサインインの失敗)を参照）。
- 本文を読めなかった管理リクエスト。そのあと、レスポンスを返さずに接続を閉じる。

  ```text
  The request of an administration call (<action>) could not be read (<status>); the connection was closed.
  ```

- 拒否したリクエストのプルーフと、失敗した確認（`elm-server` と同じ `A request proof was refused (<route>): <reason>`）。デバイスのルート、`POST /v1/offline`、`POST /v1/admin/offline` で書く。
- 本文を読めなかった、デバイスのルートか `POST /v1/offline` へのリクエスト（`elm-server` と同じ `A device request (<route>) could not be read (<status>); the connection was closed.`）。
- `Debug` レベルでは、アクセストークンを拒否した理由を `An access token was refused: <reason>` として書く（[拒否したアクセストークン](#拒否したアクセストークン)を参照）。
- アクセストークンを確かめるときに ID プロバイダーの鍵を読めなければ、次の警告（イベント 13）を書く。

  ```text
  The identity provider's keys cannot be read: <reason>
  ```

### 書かないエントリー

`Microsoft.AspNetCore.Server.Kestrel` は、次の場合にはエラー `An unhandled exception was thrown by the application.` を書かない。

- リクエストの本文のチャンクが不正なときや、本文が届くのが遅すぎたとき。代わりに、プログラムが `A device request (<route>) could not be read …` か `The request of an administration call … could not be read …` を書く（上の `elm-server` と `elm-service` のメッセージを参照）。
- クライアントがリクエストの本文の途中で接続をリセットしたとき。

リクエストごとの Web ホスト自身のエントリー `Request starting …` と `Request finished …` は書かない。これらはリクエストのパス、クエリ文字列、`Host` ヘッダーを含むので、プログラムは、そのカテゴリ `Microsoft.AspNetCore.Hosting.Diagnostics` を `Warning` より下では書かない。

- `Logging` の下の設定は、このカテゴリを指すものでも、このカテゴリに当たる `*` のパターンでも、プロバイダー `Console` や `EventLog` のものでも、`Default` でも、これを下げられない。
- `None` のように `Warning` より上のレベルを求める設定は、このカテゴリにもそのまま効く。

管理画面のサインインは、ASP.NET Core の部品である OpenID Connect のハンドラーが処理する。`elm-service` は、このハンドラーのエントリー（カテゴリ `Microsoft.AspNetCore.Authentication.OpenIdConnect.OpenIdConnectHandler`）を、どのレベルでも書かない。これらは、`/auth/callback` への戻りのクエリの `error`、`error_description`、`error_uri` を改行も含めて引用し、リクエストが送った Cookie の値も引用する。`Logging` の下の設定は、上で挙げたどの形でも、これらを書くようにはできない。

管理 API の OIDC のアクセストークンは、ASP.NET Core の JwtBearer のハンドラーが確かめる。そのエントリーのカテゴリは `Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerHandler` だ。`elm-service` は、このエントリーもどのレベルでも書かない。その理由の文は、管理 API に届く誰もが送れるトークンの `kid` と `iss` を引用するからだ。

### 管理画面のサインインの失敗

サインインが失敗した理由は、OpenID Connect のハンドラーのエントリーの代わりに、`elm-service` の 2 つの警告にある。

```text
An admin UI sign-in was refused: <reason>
The identity provider cannot be reached for the admin UI's sign-in: <reason>
```

下で述べる ID プロバイダー自身の答えを除き、理由は、リクエストの文字を含まない。理由は次のどれかになる。

- ID プロバイダーが `error` を付けて `/auth/callback` に戻したとき:
  - コードが、RFC 6749 と OpenID Connect Core が定める認可のレスポンスの 16 個のエラーコード（`login_required` など）のどれかなら `the identity provider answered <code>`。大文字と小文字を区別して照合する。
  - それ以外のコードなら `the identity provider answered an error code that is not registered`。

  サービスは、受け取った文字ではなく、自分の一覧にあるコードを書く。
- ほかの理由は、決まった文か、失敗のメッセージと、そのあとに ` ---> ` で続く内側の例外のメッセージである。

たとえば、ID プロバイダーのトークンエンドポイントがサービスを拒否したときの理由は次のようになる。

```text
Message contains error: 'invalid_client', error_description: 'error_description is null', error_uri: 'error_uri is null'.
```

この中のエラーとその説明は、ID プロバイダーが返したものを、そのまま書いたものである。そのため、`/auth/callback` に送られたコードのように、ID プロバイダーが答えの中で引いたリクエストの値も、そこに現れる。

次のものは、どのエントリーにもない。ID プロバイダー自身のログで確かめる。

- `/auth/callback` への戻りの `error_description` と `error_uri`。
- トークンエンドポイントが JSON で返したエラーの HTTP の状態コード。

### 拒否したアクセストークン

トークンを拒否した理由は、JwtBearer のハンドラーのエントリーの代わりに、`elm-service` の次の `Debug` のエントリーにある。

```text
An access token was refused: <reason>
```

理由は次のどれかになる。

- ライブラリのメッセージのコード（見つからない鍵なら `IDX10503`、別の発行元なら `IDX10205`、期限を過ぎたトークンなら `IDX10230` など）。
- サービス自身の文（`The token's typ is not at+jwt or JWT.` など）。
- `no token`。
- `the access token is not valid`。

理由はトークンの値を含まない。そのため、断ったトークンが持っていた `kid` や `iss` は、ログに残らない。自分のトークンが断られた理由を調べるには、次のようにする。

1. トークンのヘッダーとペイロード（base64url の JSON）をデコードする。
2. `kid` を ID プロバイダーの鍵と、`iss` を `oidc.issuer` と比べる。

### 起動時のエラー

起動する前にプログラムを止めたエラーは、このログには入らない。

- `elm-server` は `error:` と理由を標準エラー出力に書く（Windows サービスとして動くときは、イベントログにも書く）。
- `elm-service` は理由を標準エラー出力に書く。

終了コードは [elm-server の設定](server-configuration.md#コマンドラインと終了コード)と [elm-service の設定](service-configuration.md#コマンドラインと終了コード)にある。

### Windows サービスとしての `elm-server`

Windows サービスとして動く `elm-server` の標準出力と標準エラー出力は、どこにも届かない。そのため、`elm-server` は代わりに、Windows の Application ログに、ソース `elm-server` で書く。

- 運用ログ: 各メッセージは、そのイベント番号をイベント ID とするエントリーになる。たとえば `server.stopped: 0 leases were not returned` のイベント ID は 2 だ。
  - 既定では `Warning` 以上のエントリーだけを書く。リクエストごとの `Information` のエントリーが Application ログを埋めてしまうためだ。そのため、既定では、サーバーの起動と停止（`server.started: …` と `server.stopped: …`）はイベントログに出ない。
  - イベントログのレベルを変えるには、プロバイダー `EventLog` に対して設定する。
    - `Logging__EventLog__LogLevel__Default=Information` は、上の `Microsoft.AspNetCore.Hosting.Diagnostics` を除くすべてのカテゴリを変える。
    - `Logging__EventLog__LogLevel__elm-server=Information` はサーバー自身のカテゴリだけを変える。ほかのカテゴリは `Warning` のままだ。
  - `Logging__LogLevel__Default` のような、すべてのプロバイダーに対する設定では、イベントログは変わらない。
- 起動できずに止まるときの行: 終了コード 1 か 2 で終わる前の `error:` の行も、イベント ID 50 のエラーとして書く。サーバーライセンスがないときは、この行が、インストール鍵のサムプリントと、マシンフィンガープリントを示す。

ソース `elm-server` は、最初のエントリーを書くときに登録される。登録には管理者の権限が要り、LocalSystem はこれを持つ。

- ソースを登録できないときは、イベントログには何も書かれない。そのとき .NET は、ソース `Application` で `Unable to log .NET application events.` のエントリーを 1 つだけ書こうとする。
- 通常のユーザーアカウントで動かすサービスでは、管理者が先にソースを登録しておく。

Windows 11 では、Application ログは、そのマシンにサインインするどのユーザーも読める。標準出力と標準エラー出力は、サーバーを起動したプログラムにしか届かない。

## 利用ログ

利用ログには、リース、借用、拒否と、書き込むプログラム自身のイベント（起動や停止など）を記録する。監査や課金の問い合わせのための記録で、シートの数え方はこのログに依存しない。書き込みに失敗しても、そのことを運用ログに書くだけで、リクエストは失敗させない。

### 書き込むプログラムと場所

| プログラム | 書き込む条件 | ファイル | 設定 |
| --- | --- | --- | --- |
| `elm-server` | 常に書き込む | `log.usage` のパスと同じ場所の `<name>-<UTC time>.jsonl` | `log.usage`（`ELM_LOG_USAGE`） |
| `elm-service` | `usageLog.directory` を設定したノードだけ | そのフォルダーの `usage-<node>-<UTC time>.jsonl` | `usageLog.directory`（`ELM_USAGELOG_DIRECTORY`） |

- `elm-server` では、`<name>` は `log.usage` のファイル名から拡張子を除いたものだ。既定の `usage.jsonl` なら `usage-<UTC time>.jsonl` になる。
- `log.usage` の相対パスは、サーバーのデータフォルダー（`dataDirectory`）からのパスになる。
- `elm-service` では、`<node>` はノード名 `node.name`（`ELM_NODE_NAME`）だ。
- `elm-service` では、チェーンはノードごとに 1 本。書き込んでいるあいだ、ノードは `usage-<node>.lock` も保持する。
- 名前の UTC 時刻は `yyyyMMddTHHmmssfffZ` の形で、たとえば `usage-20270125T093000123Z.jsonl` になる。名前を並べ替えると時刻の順になる。時計が戻っても、新しいファイルの名前が最新のファイルより前に来ることはない。
- 起動のたびと、UTC で日付が変わるたびに、新しいファイルを始める。
- 名前がこの形でも、数字が実在する日時を表していないファイル（たとえば 13 月を指す `usage-20271301T000000000Z.jsonl`）は、ログのファイルではない。
  - プログラムはそのファイルを読まず、次のファイルの名前を決めるときにも使わない。
  - 起動のたびと、動いているあいだは UTC の 1 日に 1 度、運用ログに次の警告を書く。

    ```text
    The file <name> has the name of a usage log file but no real date and time; it is not read as one.
    ```

  - プログラムはファイルをそのまま残す。警告を止めるには、ファイルをフォルダーの外へ移すか、削除する。
  - `elm log verify` は、フォルダーの中のそういうファイルを検証せず、次の警告でそのファイルを示す。

    ```text
    warning: <name>:0: The file's name has the form of a log file's name but no real date and time; the file was not verified.
    ```

    ファイルのパスを直接指定すれば、検証する。
  - ログのファイルの名前をこの形に変えると、削除したときと同じく、フォルダーを指定した検証から外れる。
    - 名前を変えても、削除より多くは隠せない。こうして検証から外れるのは、削除したときと同じく、新しいほうのファイルだけである。
    - 途中のファイルの名前を変えると、そのあとのファイルとのつながりが切れ、`elm log verify` はそれを誤りとして報告する。
- 時刻 `99991231T235959999Z` より後の名前は付けられない。最新のファイルの名前がこの時刻のとき、プログラムは起動しない。エラーは、利用ログに書き込めないことを伝え、次の文で終わる。

  ```text
  No file name comes after <name>, the newest file of the log.
  ```

  そのファイルをフォルダーの外へ移してから、プログラムを起動し直す。
- 同じ名前の別のノードがすでにそのフォルダーに書き込んでいると、`elm-service` のノードは起動しない。各ノードは自分のファイルだけを書く。すべてのノードのファイルを集めるのは運用者の役目だ。
- 新しいファイルは `<name>-<UTC time>.jsonl.partial` という名前で書き、最初の行とその署名がディスクに書き出されてから、本来の名前に変える。
  - 停止で残ったこのログのそのようなファイルは、起動時に消す。イベントの行は入っていない。
  - 消すのは、`.partial` を除いた名前がこのログのファイル名になっているものだけだ。そのため、`elm-service` のノードは、名前の始まりが同じ別のノードのファイルを消さない。
- 古いファイルは、運用者が削除するまで残る。
- `elm-server` は借用の記録も保持する。データフォルダーの `borrows-<UTC time>.jsonl` だ。これは別のログで、[elm-server の借用の記録](#elm-server-の借用の記録)で説明する。

利用ログの 1 つのファイルが作られてから消えるまでは、次のとおり。

```mermaid
stateDiagram-v2
    [*] --> Partial: 起動、または UTC で日付が変わったとき
    Partial: name-UTC time.jsonl.partial
    Partial --> Named: 最初の行とその署名がディスクに書き出された
    Partial --> Removed: 停止で残り、次の起動が消す
    Partial --> Removed: 始めている途中で書き込みに失敗した
    Named: name-UTC time.jsonl
    Named --> Closed: UTC で日付が変わるかふつうに停止するとき、auth 行を書いてから
    Named --> Closed: 書き込みに失敗し、次の書き込みが chain.reset でファイルを始める
    Closed --> [*]: 運用者が削除する
    Removed --> [*]
```

ふつうの停止をせずに終わったプログラムは、最後の `auth` 行を書かない。最後の署名より後の行はファイルに残り、`elm log verify` はそれを警告する（[利用ログの検証](#利用ログの検証)を参照）。

### 行の形式

各行は、1 つの JSON オブジェクトと改行からなる（JSON Lines）。どの行も、次の項目で始まる。

| 項目 | 値 |
| --- | --- |
| `type` | イベントまたは行の種類。 |
| `ts` | 時刻。Unix 秒で表す。 |

ほかの項目は、種類によって異なる。たとえば、`elm-server` がリースを認めたときの行は次のようになる（値は架空のもの）。

```json
{"type":"lease.acquired","ts":1800000000,"lic":"LIC-0042","feat":"pro","n":1,"key":"q3V9xYc0lJm2nRtA8sKdE4fGhUiOpWzX1bN5vC7eY6M","lease":"Xk2bQ9rT4mVn8sLp0wZa1g","host":"ws-12","user":"alice","app":"2.1.0"}
```

### 署名に関わる行とチェーン

1 本のチェーンのファイルを、最初の行と `auth` 行がどうつなぐかを次に示す。

```mermaid
flowchart LR
    subgraph F1["あるファイル"]
        S1["chain.start か chain.reset<br/>鍵の項目を持つ"] --> A1["最初の auth 行"]
        A1 --> E1["イベントの行"]
        E1 --> L1["最後の auth 行<br/>prev: 1 つ前の auth 行の SHA-256"]
    end
    subgraph F2["次のファイル: チェーンが続く"]
        S2["chain.start<br/>prev: file と auth"] --> A2["最初の auth 行"]
        A2 --> E2["イベントの行"]
    end
    subgraph F3["さらに後のファイル: チェーンを続けられない"]
        R3["chain.reset<br/>prev: file と first、reason"] --> A3["最初の auth 行<br/>n = 1、prev は空"]
    end
    L1 -- "prev.auth: 最後の auth 行の SHA-256" --> S2
    A2 -. "prev.first: 最初の auth 行の SHA-256" .-> R3
```

| 種類 | 位置 | 項目 |
| --- | --- | --- |
| `chain.start` | 前のファイルのチェーンを続けるファイルの最初の行 | `stream`（`usage`）。`prev`: `file`（前のファイルの名前。このファイルの前にある、ログのいちばん新しいファイル）と `auth`（前のファイルの最後の `auth` 行の SHA-256 を base64url で表したもの）。前のファイルがなければ `prev` ごと省く。そのあとに、後述の鍵の項目が続く。 |
| `chain.reset` | チェーンを続けられないファイルの最初の行。前のファイルを読めない、前のファイルの最後の 1 MiB に署名がない、または書き込みに失敗した場合に使う | `stream`（`usage`）。`prev`（表の下の注を参照）。そのあとに `reason` と、後述の鍵の項目が続く。 |
| `key.changed` | `elm-server` だけ。動作中にサーバーライセンスが変わったとき | `license`（新しいサーバーライセンスのファイル）、`key`（JWK で表した新しい公開鍵）。次の署名はまだ古い鍵で作り、それより後の署名は新しい鍵で作る。 |
| `auth` | 6 つの時点。表の下の注を参照 | `sig`: `elm-log+jws` のトークン。 |

`chain.reset` についての注:

- `prev` は、`file`（`chain.start` と同じく、前のファイルの名前）と `first`（前のファイルの最初の `auth` 行の SHA-256 を base64url で表したもの）を持つ。
  - `first` は、前のファイルの頭に `auth` 行がなければ空の文字列で、ファイルを読めなければ省く。
  - 前のファイルがなければ `prev` ごと省く。
  - チェーンは続かないので、`prev` に `auth` はない。
- 署名の番号は 1 から振り直す。
- 前のファイルは、`reason` が名指すファイルと違うことがある。次の 2 つの場合、前のファイルは、`reason` が名指すファイルの前のファイルになる。
  - 書き込みに失敗した新しいファイルを作れなかったとき。
  - `--set-aside-broken-records` のあと。

`auth` についての注: `auth` 行を書くのは次のときだ。

- 各ファイルの冒頭の行のあと。
- `key.changed` の行の直後。
- 100 行ごと。
- 書き込み待ちの行があれば 60 秒ごと。
- ファイルを閉じる前。
- 管理者の指示があったとき。

起動時、プログラムは前のファイルの最後の 1 MiB を末尾から読み、最初に見つけた `auth` 行からチェーンを続ける。その行より後の行は、中身が何であっても読み飛ばす。途中で切れた行、JSON でないテキスト、`auth` 行でない JSON が、これに当たる。`chain.reset` で始めるしかないときは、理由を添えた警告を運用ログにも書く。

`chain.reset` の `reason` は、ファイルを名前だけで示し、フォルダーは含まない。そのファイルは、書き込みに失敗した新しいファイルを作れなかったときと、`--set-aside-broken-records` のあと（上の `chain.reset` についての注を参照）を除いて、前のファイルである。

| `reason` | 場合 |
| --- | --- |
| `the previous file <name> cannot be read` | 前のファイルを開けないか、読めない。 |
| `no signature was found at the end of the previous file <name>` | 前のファイルの最後の 1 MiB に `auth` 行がない。 |
| `a write to <name> failed` | ファイル `<name>` に行か署名を書き込めず、次の書き込みでこのファイルを始めた。表の下の注を参照。 |
| `the broken record <name> was set aside by the operator` | 借用の記録だけ。サーバーを `--set-aside-broken-records` 付きで起動し、ファイル `<name>` を退避した。 |

`a write to <name> failed` についての注:

- 新しいファイルを始めている途中で失敗したときは、そのファイルは消してある。そのあとは次のようになる。
  - その前のファイルが最後の署名を書いて閉じてあれば、次のファイルはそこから `chain.start` でチェーンを続ける。
  - 失敗した新しいファイル自体が、書き込みの失敗のあとの `chain.reset` だったときは、次のファイルはその前の理由をそのまま持つ。
- 原因は運用ログにある。ライセンスの読み直しを借用の記録に書き込めなかったときは、読み直しへのレスポンスにある。

最初の行にある鍵の項目は、どの鍵がそのファイルに署名するかを示す。

| プログラム | 項目 |
| --- | --- |
| `elm-server` | `license`（サーバーライセンスのファイル）と `key`（ここでは、[サムプリント](../explanation/devices-and-proofs.md#インストール鍵)ではなく、JWK で表したサーバーの公開鍵）。サーバーはインストール鍵で署名する。 |
| `elm-service` | `node`（ノード名）と `certificates`（サービスのログ用の署名鍵の鍵証明書。`elm-cert+jws` を 1〜4 個）。 |

`auth` トークンのペイロードは次のとおり。

| 項目 | 値 |
| --- | --- |
| `ver` | `1`。 |
| `iat` | 署名した時刻。Unix 秒で表す。 |
| `jti` | 署名の一意な ID。 |
| `stream` | `usage` か `borrows`。 |
| `n` | ここでは、シート数ではなく、チェーンの中でのこの署名の番号。1 から始まる。 |
| `prev` | 前の `auth` 行の SHA-256（改行を含む）を base64url で表したもの。新しいチェーンの最初では空。 |
| `digest` | この署名が対象にする行の SHA-256（改行を含む）を base64url で表したもの。 |
| `lines` | 対象にする行の数。 |

すぐに署名させる管理者の指示は、`elm-server` では `elm server seal` か `POST /admin/v1/log/seal`、`elm-service` では `POST /v1/admin/usage-log/seal` だ。

### `elm-server` のイベント

リースの行には、イベントで分かる範囲で、`lic`（サーバーライセンスの ID）、`feat`（機能）、`n`（シート数）、`key`（クライアントのインストール鍵のサムプリント）、`lease`（リース ID）が入る。`code` と `result` には、`ELM_NO_SEATS` のようなエラーコードの名前が入る。コードの一覧は[エラーコード](error-codes.md)にある。

| 種類 | 書き込むとき | 項目 |
| --- | --- | --- |
| `lease.acquired` | リースを認めたとき | `lic`、`feat`、`n`、`key`、`lease`。クライアントが送った場合は `host` と `user`。送られた場合は `app` |
| `borrow.started` | 借用を認めたとき | `lease.acquired` と同じ |
| `overage` | リースを認めたことで、使用中のシート数がライセンスのシート数を超えたとき | `lic`、`feat`、`n`、`key`、`lease`、`inUse` |
| `lease.renewed` | リースを更新したとき | `lic`、`key`、`lease`、`cloneFlagged` |
| `lease.released` | クライアントがリースを返却したとき、または管理者がリースを強制的に返却したとき | `lic`、`feat`、`n`、`key`、`lease` |
| `borrow.returned` | クライアントが借用を早期返却したとき | `lic`、`feat`、`n`、`key`、`lease` |
| `lease.expired` | リースが更新されずに期限切れになったとき | `lic`、`feat`、`n`、`key`、`lease` |
| `borrow.expired` | 借用が終わったとき | `lic`、`feat`、`n`、`key`、`lease` |
| `lease.reclaimed` | サーバーの再起動のあと、クライアントがリースを再登録したとき | `lic`、`key`、`lease`、`cloneFlagged` |
| `lease.denied` | 拒否したリースの取得、リースの更新、リースの再登録、早期返却。クローンとして止めたリースの返却を拒否したものも含む。60 秒ごとと停止時に件数を書く | `feat`（表の下の注を参照）、`code`、`count` |
| `admin.denied` | 正しいトークンのない管理リクエスト。60 秒ごとと停止時に件数を書く | `code`（`ELM_UNAUTHORIZED`）、`count` |
| `admin.action` | 正しいトークンのある管理リクエスト | `action`、`target`、`result`（表の下の注を参照） |
| `server.started` | サーバーが起動したとき | `lic`、`key`（ここではサーバーの鍵 ID。クライアントのものではなく、サーバー自身のインストール鍵のサムプリント）、`borrows`（復元した借用） |
| `server.stopped` | サーバーが停止したとき | `leases`（返却されていないリース） |
| `records.set_aside` | `--set-aside-broken-records` で動かしたサーバーが、起動中、待ち受けを始める前に、壊れた借用の記録を退避したとき。そのあと待ち受けに失敗した起動でも、この行は残る | `file` |
| `license.refreshed` | サーバーライセンスを `elm-service` から更新したとき | `lic`、`token`（トークン ID）、`seq` |
| `license.refresh_failed` | サーバーライセンスの更新に失敗したとき | `stage`（`start`、`write`、`reload`、`service` のいずれか）、`code` |

項目についての注:

- `lease.denied` の `feat`:
  - 早期返却と、`ELM_CLONE_DETECTED` で拒否した返却では、リースの機能。
  - リースの取得では、リクエストが求めた機能。サーバーライセンスが付与している場合だけ付く。
- `admin.action`:
  - `action` は `status`、`leases`、`release`、`reload`、`seal` のいずれか。
  - `target` は `release` のリース ID。リクエストの ID がリース ID の形でなければ付かない。
  - `result` はエラーコードの名前。レスポンスが終わる前に接続が閉じたときは `ELM_NETWORK_ERROR`、サーバーの内部で操作が失敗したときは `ELM_INTERNAL_ERROR` になる。

拒否の行は、期間内の 1 つの種類（機能とコードの組）の件数を表す。1 つの期間に数える種類は 100 までで、それを超えた分は機能を区別せずに数える。リクエストが求めた機能のうち、サーバーライセンスが付与していないものの名前は書かないので、そうした拒否は、コードごとに 1 つの種類にまとまる。

### `elm-service` のイベント

リースの行には、次の項目が入る。

- `lic`: ライセンス ID。
- `prd`: 製品の `code`。アプリやライセンスファイルが使う `acme-cad` のような製品 ID だ。管理 API での製品の `id` ではない。
- `feat`: 機能。
- `n`: シート数。
- `key`: デバイスのインストール鍵のサムプリント。
- `lease`: リース ID。
- `exp`: リースの有効期限。Unix 秒で表す。

`code` にはエラーコードの名前が入る。[エラーコード](error-codes.md)を参照。ライセンスキーは書き込まない。アクティベーション、管理操作、クローン検出は、このログではなく監査ログに入る。

| 種類 | 書き込むとき | 項目 |
| --- | --- | --- |
| `lease.acquired` | リースを認めたとき | `lic`、`prd`、`feat`、`n`、`key`、`lease`、`exp`。ポリシーで残す設定なら `host` と `user`。送られた場合は `app` |
| `borrow.started` | 借用を認めたとき | `lease.acquired` と同じ |
| `lease.renewed` | リースを更新したとき（最後のトークンをもう一度返す再試行は書かない） | `lic`、`prd`、`feat`、`n`、`key`、`lease`、`exp` |
| `lease.released` | リースが返却されたとき | `lic`、`prd`、`feat`、`n`、`key`、`lease`、`by`（`device` か `admin`） |
| `borrow.returned` | 借用が早期返却されたとき、または管理者が借用を解放したとき | `lease.released` と同じ |
| `lease.expired` | 期限切れのリースを、片付けの処理が削除したとき | `lic`、`prd`、`feat`、`n`、`key`、`lease` |
| `borrow.expired` | 終わった借用を、片付けの処理が削除したとき | `lic`、`prd`、`feat`、`n`、`key`、`lease` |
| `lease.denied` | リースのルールで拒否したリースの取得、リースの更新、返却。60 秒ごと、停止時、seal の指示のときに件数を書く。プルーフの不備、レート制限（`429`）、本文のサイズ（`413`）による拒否は数えない | `feat`（リースの機能。リースの取得では、リクエストが求めた機能で、ライセンスが付与している場合だけ付く）、`code`、`count` |
| `service.started` | ノードが起動したとき。リクエストを受け付ける前に書く | `node` |
| `service.stopped` | ノードが停止したとき、または `service.started` を書いたあとで起動に失敗したとき（たとえば、待ち受けられないとき） | `node` |

行は、リクエストによる変更をコミットしたあとに書く。期限切れのリースは、片付けの処理でそのリースを削除したノードが 1 回だけ書く。

### 利用ログの検証

```text
elm log verify <files or folders>... [--product <ID>] [--node <name>] [--stream usage|borrows] [--trust <file>]... [--revoked <kid>]... [--license <ID>] [--json]
```

すべてのオプションは [`elm log verify`](elm-cli.md#elm-log-verify) に載せている。利用ログについては次のとおり。

- ログのファイル、またはそれを入れたフォルダーを指定する。ファイルは名前の順に、古いものから検証する。
- フォルダーを指定すると、その中の `usage-<UTC time>.jsonl` という名前のファイルを指定したことになる。`--node` があれば `usage-<node>-<UTC time>.jsonl` だ。次のファイルは、フォルダーを指定しても見つからない。
  - `--node` のないときの、`elm-service` のファイル。フォルダーにほかの利用ログのファイルがなければ、エラーは `No usage log file was found; for elm-service's files, add --node <name>.` になる。
  - `log.usage` の名前が `usage` でない `elm-server` のファイル。たとえば `server.jsonl` なら `server-<UTC time>.jsonl` になる。これらのファイルは、パスで指定する。
- `--product` は、`elm-server` のログでは必要で、`elm-service` のログでは要らない。
- `--node` は、`elm-service` の利用ログのフォルダーから、そのノードの `usage-<node>-<UTC time>.jsonl` のファイルを選ぶ。ファイルのパスと一緒には使えない。
- `--license` は、各ファイルに署名していなければならないサーバーライセンスを指定する。
  - ファイルが通るのは、その行に署名したサーバーライセンスがすべて、指定したものであるときだけだ。
  - 動いているあいだに別の ID のサーバーライセンスを読み込み直したサーバーは、同じファイルに新しい鍵で書き続ける。そのため、そのファイルは 2 つの ID を持ち、どちらを指定しても通らない。
  - 通らないファイルはエラーになり、メッセージは次のどれかになる。
    - 指定したものと違う ID を 1 つだけ持つファイル:

      ```text
      The file is signed by the key of server license <ID>, not of <expected ID> (--license).
      ```

    - ID を 2 つ以上持つファイル。そのうちの 1 つが指定した ID でも、こうなる:

      ```text
      The file is signed by the keys of server licenses <ID>, <ID>, not only of <expected ID> (--license).
      ```

    - `elm-service` のファイル:

      ```text
      The file is a log of elm-service, not of server license <expected ID> (--license).
      ```

- `--json` は、`intact`、`files`、`entries`、`issues`（それぞれ `file`、`line`、`severity`、`message` を持つ）、`licenses`（それぞれ `file` と、サーバーのログなら `licenseIds` を持つ。`licenseIds` は、ファイルに署名したすべてのサーバーライセンスを、最初に署名した順に並べた配列だ）を書き出す。

このコマンドは、次の順に確かめる。

1. 各ファイルの最初の行にある鍵の情報を、その行の時刻でのトラストストアと照らし合わせる。`elm-server` ならサーバーライセンス、`elm-service` ならログ用の鍵証明書だ。
2. すべての `auth` 行、各ファイルの中のチェーン、ファイルからファイルへのチェーン。

テキストの出力は、次の順に出す。

- 問題ごとに 1 行ずつ、`error: <file>:<line>: <message>` か `warning: ...`。
- 最初の行を確かめられたファイルごとに 1 行ずつ、`file: <file>: server license <ID>` か `file: <file>: elm-service`。
- `intact: <files> file(s), <lines> event line(s)` か `NOT INTACT: ...`。

`file:` の行には、ファイルに署名したすべてのサーバーライセンスを、最初に署名した順に、コンマと空白で区切って出す。たとえば次のようになる。

```text
file: usage-20260115T093000000Z.jsonl: server license lic-a, lic-b
```

最初の行を確かめられないファイルはエラーになり、`file:` の行にも `licenses` にも出ない。

フォルダーにあるそのストリームのファイルが、どれも名前が実在する日時を表していないなら、確かめるファイルがない。そのときコマンドは、その警告を標準エラー出力に書いてから、次のエラーを書き、終了コード 2 で終わる。

```text
No usage log file was found.
```

`--stream borrows` では、エラーは `No borrows log file was found.` になる。

| 終了コード | 意味 |
| --- | --- |
| 0 | 完全。エラーがない。警告はあってもよい。 |
| 1 | 完全でない。エラーが 1 つ以上ある。 |
| 2 | 入力が正しくない。たとえば、ファイルでもフォルダーでもないパスを指定した、ログファイルが 1 つも見つからない。 |

エラーになるのは次のものだ。

- 読めないファイル、空のファイル。
- JSON オブジェクトでない行（JSON でないテキストや、`[]`、`123` のような JSON）、1 MiB より長い行。
- 行の `type`、最初の行、`auth` 行、`key.changed` 行にある、Unicode として正しくない文字列（たとえば、対になる相手のないエスケープ `\ud800`）。
- `chain.start` でも `chain.reset` でもない最初の行、最初の行より後にあるチェーンの行。
- 別のストリーム、検証に通らない鍵の情報、ファイルの鍵によらない署名。
- 一致しない `digest` や行数、`prev` や `n` の途切れ、`key.changed` のあとに古い鍵の署名がないこと。
- ファイルとファイルのあいだで欠けたファイルや途中で切られたファイル。
  - `chain.reset` で始まるファイルの直前では、消された前のファイルと、前のファイルの名前に変えた別のファイルが、これに当たる（`chain.reset` の行は、前のファイルの名前と、その最初の `auth` 行のハッシュを持つため）。
  - `chain.start` か `chain.reset` で始まるファイルで、最初の行が、直前のファイルとは別のファイルを名指すとき。`<name>` は最初の行が名指すファイルで、名指していなければ `nothing` になる。

    ```text
    The file follows '<name>', not '<previous file>': a file is missing.
    ```

  - `chain.reset` で始まるファイルで、前のファイルの最初の `auth` 行が、`chain.reset` の行が名指すものでないとき。

    ```text
    The file follows another file named '<previous file>': that file was replaced or cut.
    ```

  - `chain.start` で始まるファイルで、前のファイルの最後の `auth` 行が `chain.start` の行が名指すものでないとき。前のファイルを読めないときや、前のファイルがチェーンの行で始まらないときも、これになる。

    ```text
    The link to '<previous file>' does not match its last signature: that file was cut or changed.
    ```

- 別のライセンスのもとで、前のファイルの最後の鍵とは違う鍵で続くファイル。
- 1 つのチェーンに混ざったサーバーのファイルと `elm-service` のファイル。
- `elm-service` では、別のノードを名乗るファイル、`node` のない最初の行（`--node` を指定しなくてもエラー）、`key.changed` の行。

警告になるのは次のものだ。

- 理由を添えた `chain.reset`。
- 最後の署名より後の行。
- 途中で切れた最後の行。ファイルを最後まで読み、それより前にエラーがなかったときだけ出る。
- 移動したサーバー（同じサーバーライセンスの別の鍵）。
- 置き換えられた `elm-service` の署名鍵。
- フォルダーの中にあって、名前がログのファイルの形でも実在する日時を表していないファイル（検証しない）。

次のものは検出されない。

- 次のファイルがない最新のファイルを削除したり、途中で切ったりすること。
- いちばん古いファイルを削除すること。渡された最初のファイルをチェーンの始まりとみなすためだ。
- プログラムが止まっているあいだに、新しいほうのファイルを削除したり、最新のファイルを署名の行の直後で切ったりすること。次の起動が、残ったいちばん新しいファイルからチェーンを続けるためだ。
- `chain.reset` の直前のファイルを、その署名のどれかの位置で切ること。`chain.reset` の行は、前のファイルの最後の署名を名指さないためだ。
- `chain.reset` が前のファイルを読めなかったとき（`prev` に `first` がないとき）に、別のファイルをそのファイルの名前に変えること。

## elm-server の借用の記録

借用中のクライアントはネットワークから離れているので、サーバーの再起動のあとにリースを再登録できない。そこで `elm-server` は、借用と早期返却をすべて借用の記録に書き込み、起動時に読み戻す。終わっていない借用は、再起動をまたいでシートを保持し続ける。記録にはこれ以外のものは入らない。サーバーはデータベースを持たない。

### ファイル

- サーバーのデータフォルダー（`dataDirectory`）の `borrows-<UTC time>.jsonl`。時刻の形は利用ログと同じで、たとえば `borrows-20270125T093000123Z.jsonl` になる。利用ログと違い、専用の設定はない。
- 新しいファイルを始めるのは、次のときだ。
  - 起動のたび。
  - 1 分ごとに動くサーバーのタイマーが、UTC で日付が変わってから最初に動いたとき。
  - 起きるたびに書いたイベントの行（`borrow.started`、`borrow.returned`、`leases.until`）がファイルに 1,000 行たまってから、そのタイマーが最初に動いたとき。ファイルを始めたときに書き写した行は数えない。

- 新しいファイルをこれらのときに始めるので、日付が変わってから最初の 1 分ほどの借用と返却は前の日のファイルに入ることがあり、1 日にファイルがいくつもできることがある。
- 新しいファイルでは、チェーンの行とその署名の次に、期限の切れていない借用と、過去 30 日の早期返却を書き写す。そのため、最新のファイルだけで全体の状態が分かる。
- 書き写した行の `ts` は、書き写した時刻になる。
- 新しいファイルは `borrows-<UTC time>.jsonl.partial` という名前で書く。チェーンの行と書き写した行が署名されてディスクに書き出されてから、本来の名前に変える。その前にサーバーが止まると `.partial` のファイルが残る。次の起動は、次のことをする。
  - そのファイルを消す。
  - すべての借用と返却を持つ前のファイルを読む。
  - 運用ログに次の警告を書く。

    ```text
    The borrow record file <name> was left unfinished by a stop while it was started; it was removed, and the record was read from the file before it.
    ```

- 古いファイルは、運用者が削除するまで残る。サーバーが読むのは最新のファイルだけだ。
- 利用ログと同じく、名前がこの形でも実在する日時を表していないファイルは、記録のファイルではない。運用ログの警告は、これを `a borrow record file` と呼ぶ。
- 最新のファイルの名前が時刻 `99991231T235959999Z` のとき、サーバーは起動しない。エラーは、借用の記録を読み書きできないことを伝える。そのファイルをデータフォルダーの外へ移してから、サーバーを起動し直す。
- `--set-aside-broken-records` で退避したファイルは、`borrows-broken-<UTC time>.jsonl` という名前になる。この時刻は `yyyyMMddTHHmmssZ` の形だ。サーバーはこのファイルを二度と読まない。

### 行の形式と署名

行は JSON Lines で、どの行も利用ログと同じく `type` と `ts`（Unix 秒）で始まる。記録には、`elm-server` の利用ログと同じチェーンで署名する。違いは次のとおり。

- ストリームは `borrows` で、最初の行とすべての `auth` トークンに入る。
- チェーンの行はそれだけで署名するので、最初の `auth` 行はいつもファイルの 2 行目になる。
- その次の、書き写した行と、新しいファイルを用意しているあいだに書いた借用と返却の行は、1 つの `auth` 行でまとめて署名する。
- それより後は、イベントの行ごとに `auth` 行が続く。
- 各 `auth` 行は、借用や返却が反映される前にディスクへ書き出す。
- 最初の行は、`license` と `key` を持つ `chain.start` か `chain.reset` で、サーバーはインストール鍵で署名する。動作中にサーバーライセンスが変わると、利用ログと同じく `key.changed` の行を書く。その行を書けなかったときは、記録は古いライセンスのままになる。
- 行を書けなかったときは、借用なら `ELM_INTERNAL_ERROR`、早期返却なら `ELM_RETURN_NOT_ALLOWED` で拒否する。運用ログには、次のエラーが原因とともに残る。

  ```text
  The borrow record cannot be written; the borrow or the early return is refused.
  ```

  次の行からは、`chain.reset` で始まる新しいファイルになる。
- `--set-aside-broken-records` のあとは、次のファイルが `chain.reset` で始まり、その `reason` に退避したファイルの名前が入る。`reason` は `the broken record <name> was set aside by the operator` だ。

#### 最後の `auth` 行より後の行

書き込みの直後に停止すると、最後の `auth` 行より後にイベントの行が残ることがある。起動時、サーバーはそのような行が `borrow.started` なら読むが、`borrow.returned` なら読まない。その返却をしたクライアントには、返却が成功したと伝わっていないからだ。

### イベント

| 種類 | 書き込むとき | 項目 |
| --- | --- | --- |
| `borrow.started` | 借用を認める前と、新しいファイルに期限の切れていない借用を書き写すとき | `lease`、`lic`、`seats`、`borrow`、`fp` |
| `borrow.returned` | 早期返却が反映される前と、新しいファイルに過去 30 日の返却を書き写すとき | `id`、`key`、`fp`、`at` |
| `leases.until` | 新しいファイルを始めるときに、前のライセンスか前の起動で出したリースがまだ有効でありうるときと、読み直したサーバーライセンスが効く前 | `until` |
| `server.stopped` | ふつうに止める（Ctrl+C、SIGTERM、サービスマネージャーによる停止）ときの最後。リクエストを受けなくなったあと。利用ログの `server.stopped`（`leases` を持つ）とは別の行 | `at` |

| 項目 | 値 |
| --- | --- |
| `lease` | 借用のリーストークン全体。 |
| `lic` | 借用した時点のサーバーライセンス ID。 |
| `seats` | 借用した時点で、サーバーライセンスにある、借用した機能のシート数。 |
| `borrow` | 借用した時点の、サーバーライセンスの借用の上限。単位は秒。 |
| `fp` | クライアントが送ったマシンフィンガープリント。最大 8 個の文字列の配列。それ以外の値は、フィンガープリントなしとして読む。 |
| `id` | 返却した借用のリース ID。 |
| `key` | その借用をしたクライアントのインストール鍵のサムプリント。 |
| `at` | 返却した時刻か、止めた時刻。Unix 秒で表す。 |
| `until` | 前のライセンスか前の起動でこれまでに出したリースが有効でありうる、最後の時刻。Unix 秒で表す。表の下の注を参照。 |

次の起動のあとのリースの再登録の期間は、すべての機能のシートが先にふたたび埋まらなければ、`until` の時刻より前には終わらない。いつ終わるかは[起動時の処理](#起動時の処理)にある。

たとえば、早期返却の行は次のようになる（値は架空のもの）。

```json
{"type":"borrow.returned","ts":1800003600,"id":"Xk2bQ9rT4mVn8sLp0wZa1g","key":"q3V9xYc0lJm2nRtA8sKdE4fGhUiOpWzX1bN5vC7eY6M","fp":["3f2a9c4e1b7d40a8b6e5c2d9f0a1b3c4"],"at":1800003600}
```

`lic`、`seats`、`borrow` があるので、サーバーライセンスが変わったあとの早期返却をサーバーは拒否できる。過去 30 日の返却は、インストール鍵とフィンガープリントのそれぞれに許される早期返却の回数（サーバーライセンスの `brl`）と、サーバー全体に許される回数（`sbrl`）に数える。利用ログにも同じ名前のイベントがあるが、項目は違う。2 つのログは別のものだ。

### 起動時の処理

1. サーバーは、最新のファイルを `elm log verify` と同じ方法で検証する。ファイルの最後の鍵は、サーバー自身の鍵か、同じサーバーライセンスの鍵（サーバーを別のマシンに移した場合）でなければならない。別のサーバーの記録は、壊れているとみなす。
2. 記録が壊れていると、サーバーは終了コード 1 で起動を止め、メッセージで問題を示す。`--set-aside-broken-records` を付けると、サーバーはファイルの名前を変えて退避し、その借用なしで起動し、ファイル名を入れた `records.set_aside` を利用ログに書く。
3. 完全なファイルからは、サーバーが署名したリーストークンを持ち、期限の切れていない借用を、返却済みのものを除いて復元する。
   - また、2 つの時刻を求める。
     - 署名のある `leases.until` のうち、いちばん遅い時刻。
     - ファイルの終わりに署名したライセンスのリースの期間を、起点の時刻に足した時刻。起点は、ファイルの最後の行が署名のある `server.stopped` ならその `at`、そうでなければこの起動の時刻だ。
   - 2 つの遅いほうが、この起動から今のライセンスのリースの期間が過ぎた時刻より遅ければ、リースの再登録の期間はその時刻まで続く。
   - `borrow.started` や `borrow.returned` の行のうち、項目が上の表のとおりでないものと、Unicode として正しくない文字列を持つものは、読み飛ばす。

```mermaid
flowchart TD
    V["最新のファイルを elm log verify と同じ方法で検証する"] --> K{"完全で、最後の鍵がサーバー自身の鍵か<br/>同じサーバーライセンスの鍵か"}
    K -- "はい" --> R["サーバーが署名したリーストークンを持ち、期限の切れていない借用を<br/>返却済みのものを除いて復元する"]
    R --> W["リースの再登録の期間: 手順 3 の 2 つの時刻の遅いほうが、この起動から<br/>今のライセンスのリースの期間が過ぎた時刻より遅ければ、その時刻まで"]
    K -- "いいえ: 壊れた記録" --> S{"--set-aside-broken-records があるか"}
    S -- "ない" --> X["終了コード 1 で起動を止める"]
    S -- "ある" --> A["ファイルの名前を変えて退避し、その借用なしで起動し、<br/>records.set_aside を利用ログに書く"]
```

退避、削除、書き換えをされたファイルにある借用は、その借用が終わるまで数に入らない。データフォルダーに書き込める管理者は、この方法で借用中のシートを空けられる。痕跡として残るのは、ログの `records.set_aside` と `chain.reset`、または欠けたファイルだ。

### 借用の記録の検証

```text
elm log verify <files or folders>... --product <ID> --stream borrows [--trust <file>]... [--revoked <kid>]... [--json]
```

オプション、出力、終了コード、エラーと警告は、[利用ログの検証](#利用ログの検証)と同じだ。`--product` は必須で、指定しないと各ファイルの最初の行がエラーになる。`--node` は使えない。フォルダーを指定すると、その中の `borrows-<UTC time>.jsonl` のファイルを指定したことになる。退避したファイルと、停止で残った `.partial` のファイルは含まない。これらを確かめるには、そのパスを指定する。

## 監査ログ

`elm-service` は、管理操作とデバイスの操作を、データベースの追記専用のテーブルに記録する。各行は、SHA-256 で前の行とつながっている。

### 記録するもの

- 管理 API の認証済みの呼び出しすべて。参照と拒否も含み、呼び出しのアクションと一緒に記録する。レスポンスを最後まで返せずに終わった呼び出しも記録する。
  - 成功した `GET /v1/admin/me` は行を書かない。
  - パーセントエンコードした NUL 文字を持つパスのように、サービスが読む前に Web サーバーが断ったリクエストも、行を書かない（[パスとメソッド](administration-api.md#パスとメソッド)を参照）。
- 有効な認証のない呼び出し。件数を数え、1 分ごとに 1 行の `auth.failed` として書く。ロールのクレームがどのロールにも対応しないアクセストークンの呼び出しも、その呼び出し自身の行とは別に、ここに数える。
- 管理画面のサインイン、サインアウト、セッションの変更。
- デバイスからのアクティベーション、アクティベーション解除、トライアル、見つかったクローン。トークンの更新と、拒否したデバイスのリクエストは記録しない。

API キーのような秘密は書き込まない。

### 行のフィールド

| フィールド | 値 |
| --- | --- |
| `n` | ここでは、シート数ではなく、行の番号。 |
| `ts` | 時刻。Unix 秒で保存し、管理 API は `yyyy-MM-ddTHH:mm:ssZ` の形で返す。 |
| `actorType` | `apikey`、`oidc`、`system`、`installation` のいずれか。 |
| `actorId` | `apikey` なら API キーの ID。`oidc` なら管理者の ID。`system` なら `setup` か `auth`。`installation` ならデバイスのインストール鍵のサムプリント。 |
| `action` | アクション。次の表のどれか。 |
| `target` | アクションの対象、または `null`。表の下の注を参照。 |
| `result` | `ELM_OK`、または拒否したときのエラーコードの名前（[エラーコード](error-codes.md)を参照）。レスポンスを最後まで返せずに終わった呼び出しについては、表の下の注を参照。 |
| `ip` | 送信元のアドレス、または `null`。 |
| `detail` | アクションの詳細を入れた JSON オブジェクト、または `null`。 |
| `prev` | 前の行のハッシュ（32 バイト）。 |
| `hash` | この行のハッシュ（32 バイト）。管理 API は、`prev` と `hash` を base64url で返す。 |

`target` についての注:

- ライセンス、アクティベーション、リース、セッションの ID など、アクションの対象の ID か、利用ログのファイル名が入る。
- 成功した `usagelog.list` と `usagelog.seal` では、レスポンスを返したノードの名前（`node.name`）が入る。
- ID は、パスに書かれた形ではなく、サービスが読み取った形で書く。UUID は小文字になる。
- パスの ID が ID の形でないときと、利用ログのファイル名がノードにないときは `null` になる。

`result` についての注:

- レスポンスを最後まで返せずに終わった呼び出しでは、次のようになる。
  - レスポンスが終わる前に接続が閉じたかリセットされたときは、リクエストの本文の途中でも `ELM_NETWORK_ERROR`。
  - 接続が開いたままで、リクエストの本文の形が正しくなくて読めなかったとき（たとえば不正なチャンク）は `ELM_MALFORMED`。
  - リクエストの本文が届くのが遅すぎたときは `ELM_NETWORK_ERROR`。
  - サービスの内部で操作が失敗したときは `ELM_INTERNAL_ERROR`。
- すでに保存された変更の行は、`ELM_OK` のまま残る。
- サービスが接続の切断に気づけるのは、レスポンスをすべて渡し終えるまでだ。そのあとで、呼び出し元がレスポンスを読まずに接続を閉じたときは、行の `result` は操作そのものの結果になる。

### アクション

| アクション | 記録するもの |
| --- | --- |
| `admin.create` | OIDC での最初のサインインで管理者を作った。`detail` には `issuer`、`subject`（`oidc.subjectClaim` が指すクレームの値）、`role` が入る。 |
| `admin.role` | サインインのときに管理者のロールが変わった。`detail` には `from`、`to` が入る。 |
| `admin.list` | `GET /v1/admin/admins`。 |
| `admin.disable` | `POST /v1/admin/admins/{id}/disable`。 |
| `admin.enable` | `POST /v1/admin/admins/{id}/enable`。 |
| `admin.me` | 拒否した `GET /v1/admin/me`。 |
| `session.create` | 管理画面のサインイン。`detail` には、置き換えたセッション（`replaced`）と追い出したセッション（`evicted`）が入る。拒否したサインインは、`issuer` と `subject`（`oidc.subjectClaim` が指すクレームの値）を入れた `ELM_FORBIDDEN` になる。 |
| `session.list` | `GET /v1/admin/sessions`。`detail` には `adminId` が入る。 |
| `session.revoke` | `DELETE /v1/admin/sessions/{id}`。 |
| `session.logout` | 管理画面のサインアウト。 |
| `apikey.create` | `POST /v1/admin/api-keys` と、セットアップ時の最初のキー（`actorType` は `system`、`actorId` は `setup`）。`detail` には `name`、`permissions`、`expiresAt` が入り、セットアップ時は `owner` も入る。 |
| `apikey.list` | `GET /v1/admin/api-keys`。 |
| `apikey.revoke` | `DELETE /v1/admin/api-keys/{id}`。 |
| `audit.list` | `GET /v1/admin/audit`。 |
| `audit.verify` | `POST /v1/admin/audit/verify`。`detail` には `intact`、`checked` が入る。別の確認が動いているために断った呼び出しは、`result` が `ELM_RATE_LIMITED` で、`detail` を持たない。 |
| `auth.failed` | 直前の 1 分間に失敗した認証（`actorType` は `system`、`actorId` は `auth`、`result` は `ELM_UNAUTHORIZED`）。`detail` には `count` が入る。 |
| `product.create` | `POST /v1/admin/products`。 |
| `product.list` | `GET /v1/admin/products`。 |
| `product.get` | `GET /v1/admin/products/{id}`。 |
| `product.update` | `PATCH /v1/admin/products/{id}`。 |
| `feature.create` | `POST /v1/admin/products/{id}/features`。 |
| `feature.list` | `GET /v1/admin/products/{id}/features`。 |
| `feature.update` | `PATCH /v1/admin/products/{id}/features/{featureId}`。 |
| `policy.create` | `POST /v1/admin/policies`。 |
| `policy.list` | `GET /v1/admin/policies`。 |
| `policy.get` | `GET /v1/admin/policies/{id}`。 |
| `policy.update` | `PATCH /v1/admin/policies/{id}`。 |
| `signingkey.get` | `GET /v1/admin/signing-key`。 |
| `license.create` | `POST /v1/admin/licenses`。 |
| `license.list` | `GET /v1/admin/licenses`。 |
| `license.get` | `GET /v1/admin/licenses/{id}`。 |
| `license.update` | `PATCH /v1/admin/licenses/{id}`。 |
| `license.suspend` | `POST /v1/admin/licenses/{id}/suspend`。 |
| `license.resume` | `POST /v1/admin/licenses/{id}/resume`。 |
| `license.revoke` | `POST /v1/admin/licenses/{id}/revoke`。 |
| `license.extend` | `POST /v1/admin/licenses/{id}/extend`。 |
| `license.file` | `POST /v1/admin/licenses/{id}/file`。 |
| `activation.activate` | デバイスがアクティベーションまたは再アクティベーションした（`actorType` は `installation`）。`detail` には `licenseId`、`seq`、`reactivated` が入り、オフラインのファイルでは `channel` に `offline` が入る。 |
| `activation.deactivate` | デバイスがアクティベーションを解除した（`detail` には `licenseId`、`deactivations` が入る）。または `POST /v1/admin/activations/{id}/deactivate`（`detail` には `licenseId`、`keyId` が入る）。 |
| `activation.clone` | アクティベーションのクローンが見つかった。`result` は、`deny` なら `ELM_CLONE_DETECTED`、`flag` なら `ELM_OK`。`detail` には `licenseId`、`operation`、`seq`、`lastSeq`、`strategy` が入る。 |
| `activation.offline` | `POST /v1/admin/offline`。拒否したファイルも含む。`detail` には `operation` と、`offline` を値とする `channel` が入る。 |
| `activation.list` | `GET /v1/admin/licenses/{id}/activations`。 |
| `activation.get` | `GET /v1/admin/activations/{id}`。 |
| `trial.create` | デバイスがトライアルを始めた（`actorType` は `installation`）。`detail` には `productId`、`activationId`、`expiresAt` が入る。 |
| `trial.list` | `GET /v1/admin/trials`。 |
| `trial.delete` | `DELETE /v1/admin/trials/{id}`。 |
| `lease.clone` | リースのクローンが見つかった。`result` は `activation.clone` と同じ。`detail` には `licenseId`、`feature`、`seq`、`lastSeq`、`strategy` が入る。 |
| `lease.list` | `GET /v1/admin/licenses/{id}/leases`。 |
| `lease.release` | `DELETE /v1/admin/leases/{id}`。`detail` には `licenseId`、`feature`、`seats` が入る。 |
| `usagelog.list` | `GET /v1/admin/usage-log/files`。 |
| `usagelog.get` | `GET /v1/admin/usage-log/files/{name}`。ダウンロードを始めた呼び出しの `detail` は `{"sent": ..., "size": ...}` だ。表の下の注を参照。 |
| `usagelog.seal` | `POST /v1/admin/usage-log/seal`。 |

`usagelog.get` の `detail`:

- `sent` は、レスポンスに書き出したバイト数だ。
- `size` は、ダウンロードを始めた時点のファイルの長さだ。
- 最後まで届いたダウンロードでは、`sent` と `size` が等しい。途中で終わったダウンロードでは、`sent` は呼び出し元が受け取れた量の上限になる。

権限がなくて拒否した呼び出しは、そのアクション、`result` の `ELM_FORBIDDEN`、`detail` の `{"permission": ...}` で記録する。そのレスポンスを書く前に接続が閉じていたときは、`result` が `ELM_NETWORK_ERROR` になる。`detail` は変わらない。

認証は通ったうえで拒否した呼び出しも、同じように記録する。次のものがこれに当たる。

- クレームがどのロールにも対応しないアクセストークン。`detail` には `issuer` と `subject` が入る。管理者でないユーザーなら `actorId` は `null`。
- CSRF のヘッダーがないか別のサイトから来た管理画面のリクエスト。`detail` は `{"reason": "csrf"}`。
- 拒否した管理画面のサインイン（`session.create`）。

どれも `result` は `ELM_FORBIDDEN` で、レスポンスを書く前に接続が閉じていたときは、同じ `detail` のまま `ELM_NETWORK_ERROR` になる。

場合によって、`target` と `detail` は次のようになる。

- レスポンスを最後まで返せずに終わった呼び出しでは、`target` と `detail` が `null` になることがある。サービスがそれらを知る前に、操作が止まったときだ。
- 権限がなくて拒否した呼び出しは、パスがどの ID を指していても、`target` が `null` になる。サービスはパスを読む前に拒否するためだ。その `detail` は、いつも `{"permission": ...}` だ。
- ダウンロードを始めた `usagelog.get`、ファイルを発行または処理したあとの `license.file` と `activation.offline` は、いつも、そのアクションの `target` と `detail` を持つ。

### ハッシュのチェーン

各行は、前の行のハッシュ（`prev`）と自分のハッシュ（`hash`）を持つ。そのため、行を書き換えたり、削除したり、挿入したりすると、チェーンが切れる。サービスは、リクエストがあるとチェーンを確かめる。[監査ログの検証](#監査ログの検証)を参照。

```mermaid
flowchart LR
    R1["1 行目<br/>prev: 0 のバイトを 32 個<br/>hash"] -- "hash" --> R2["2 行目<br/>prev: 1 行目のハッシュ<br/>hash"]
    R2 -- "hash" --> R3["3 行目<br/>prev: 2 行目のハッシュ<br/>hash"]
```

#### チェーンを自分で確かめる

サービスを使わずに行を確かめるには、各行のハッシュを、`n`、`ts`、`actorType`、`actorId`、`action`、`target`、`result`、`ip`、`detail`、`prev` の順に並べた列の SHA-256 として計算する。

- 各列は、4 バイトのビッグエンディアンの長さと、それに続く UTF-8 のバイト列で表す。
- 数値は 10 進の文字列で、`ts` は Unix 秒だ。
- `prev` は、長さ `0x00000020` のあとに生の 32 バイトを置く。
- `NULL` は長さ `0xFFFFFFFF` だけでバイト列を持たないので、空文字列とは区別される。
- 最初の行の `prev` は、0 のバイトを 32 個並べたものだ。

### 保持期間

| 設定 | 環境変数 | 値 | 既定 |
| --- | --- | --- | --- |
| `audit.retentionDays` | `ELM_AUDIT_RETENTIONDAYS` | 1 から 36600 日 | 省略した場合は、すべての行を残す。 |

保持期間を設定すると、サービスは 1 時間ごとに古い行を削除する。削除するのは、期間内にある最初の行より前の行だ。最後に削除した行のハッシュはチェーンの始まりとして残るので、チェーンは引き続き検証に通る。

### 監査ログの検証

| 呼び出し | 権限 | レスポンス |
| --- | --- | --- |
| `POST /v1/admin/audit/verify` | `audit.read` | `intact`（true か false）、`checked`（読んだ行の数）、`firstBroken`（つながらない最初の行の番号、または `null`）。 |
| `GET /v1/admin/audit` | `audit.read` | `items`（上のフィールドを持つ行）と `next`。クエリは `limit`（1 から 200、既定は 50）、`after`（行の番号）、`order`（既定の `asc` か、`desc`）。 |

検証では、チェーンの始まりから 1 つのスナップショットで行を読み、次のことを確かめる。

- 番号が連続していること。
- 各 `prev` が前の行のハッシュであること。
- 各ハッシュがその行と一致すること。
- 最後の行の番号とハッシュが、サービスが追記のたびに行とは別に保存している番号とハッシュと一致すること。そのため、最後の行が削除されていても、その後ろに行が足されていても見つかる。

データベースに書き込める者は、行とそのハッシュを書き換えられる。チェーンではそれを検出できない。
