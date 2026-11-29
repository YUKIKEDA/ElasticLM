---
sidebar_position: 2
---

# elm-server の設定

このページは、`elm-server` のすべての設定をまとめたものだ。`elm-server` は、顧客のネットワークでフローティングライセンスのシートをリースするオンプレミスのライセンスサーバーだ。サーバーをインストールして運用する人に向けている。サーバーの役割と、シート、リース、借用の仕組みについては、先に[フローティングライセンス](../explanation/floating-licenses.md)を読むこと。

Windows では、`elm-server` と `elm server` のコマンドに、Windows 10 バージョン 1803 か Windows Server 2019、またはそれ以降が要る。サーバーのローカルの管理 API は、Unix ドメインソケットで待ち受ける。Unix ドメインソケットは、同じマシンのプログラムどうしが、ネットワークのポートを使わずに接続するためのファイルだ（[ポート](#ポート)を参照）。Windows にも Unix ドメインソケットがあり、使えるのはこれらのバージョンからだ。このページでは、このファイルをソケットのファイルと呼ぶ。

## コマンドラインと終了コード

```text
elm-server [--config <settings.json>] [--set-aside-broken-records]
```

| 引数 | 意味 |
| --- | --- |
| `--config <path>` | JSON の設定ファイル。指定しなければ、設定は環境変数だけから読む。[設定の渡し方](#設定の渡し方)を参照 |
| `--set-aside-broken-records` | 最新の借用の記録の検証に失敗しても起動する。表の下の注意を参照 |
| `--help`、`-h` | 使い方を表示し、0 で終わる |

これ以外の引数や、パスのない `--config` はエラーになる。

`--set-aside-broken-records` の注意:

- 壊れたファイルの名前を `borrows-broken-<UTC time>.jsonl` に変える。
- そのファイルにある借用を除いて起動する。除いた借用は数えないので、その借用が終わる前に、同じシートをもう一度リースすることがある。
- この引数がなければ、借用の記録が壊れているときは起動せず、終了コード 1 で終わる。
- 借用の記録は[ログ](logs.md)で説明している。

| 終了コード | 意味 |
| --- | --- |
| 0 | サーバーが正常に止まった（Ctrl+C、`SIGTERM`、またはサービスの停止）。または、`--help` で使い方を表示した |
| 1 | サーバーを起動できない。理由は表の下に挙げる |
| 2 | 不明な引数、パスのない `--config`、または設定のエラー。場合は表の下に挙げる |

終了コード 1 か 2 で終わる前に、`elm-server` は `error:` と理由を標準エラー出力に表示する。Windows サービスとして動くときは、その行を、Application のイベントログにも、イベント ID 50 のエラーとして書く（[Windows サービス](#windows-サービス)）。

終了コード 1 になるのは、たとえば次のときだ。

- サーバーライセンスがまだない。初回の起動ではこうなる。サーバーはインストール鍵を作り、メッセージにその鍵の[サムプリント](../explanation/devices-and-proofs.md#インストール鍵)とマシンフィンガープリントを示す。

  ```text
  error: The server license '<path>' does not exist. Ask the vendor for a server license bound to this server: installation key <thumbprint>, fingerprints <fingerprints>. Or activate one with elm server activate, or elm server activate-request offline.
  ```

  対処は次のどちらかだ。
  - サムプリントとマシンフィンガープリントをベンダーに送る。ベンダーがサーバーライセンスを発行する。
  - ベンダーのライセンスキーでサーバーライセンスをアクティベーションする。オンラインなら [`elm server activate`](elm-cli.md#elm-server-activate)、オフラインなら [`elm server activate-request`](elm-cli.md#elm-server-activate-request) と [`elm server import`](elm-cli.md#elm-server-import) を使う。

  サーバーがベンダーから何を受け取る必要があるかは、[フローティングライセンス](../explanation/floating-licenses.md#elm-server-の運用)で説明している。
- パスの設定が空か、空白だけである。対象は `dataDirectory`、`license`、`tls.certificate`、`tls.key`、`trust.rootKeys` の各項目だ。メッセージは次のどれかだ。

  ```text
  error: <setting> must not be empty or only white space.
  error: trust.rootKeys must not hold an empty, white-space-only, or null entry.
  ```

- ソケットのファイル（データフォルダーの `admin.sock`）のパスが、システムの上限より長い。メッセージは次のとおり。

  ```text
  error: The path of the administration socket '<path>' is <length> bytes in UTF-8, and this system allows <limit>. Use a data folder with a shorter path.
  ```

  サーバーは、ルート鍵を読む前、データフォルダーを作る前にこれを確かめるので、この起動は何も残さない。[データフォルダー](#データフォルダー)を参照。
- システムに Unix ドメインソケットがない。このページの冒頭に挙げたバージョンより古い Windows などだ。メッセージは次のとおり。

  ```text
  error: This system has no Unix domain sockets, which the server's administration API needs. On Windows, Windows 10 version 1803 or Windows Server 2019, or later, is required.
  ```

  サーバーは、パスの長さを確かめたあと、同じ時点でこれを確かめる。
- ルート公開鍵が指定されていない。
- `trust.revokedKeyIds` に空の項目がある。
- 同じルート公開鍵が 2 回指定されている。メッセージは次のとおり。

  ```text
  error: The trust settings are not valid: A root key is given more than once.
  ```

- `trust.rootKeys` のファイルが 16 KiB より大きいか、`tls.certificate` か `tls.key` のファイルが 64 KiB より大きい。メッセージは次のどれかになる。

  ```text
  error: trust.rootKeys file '<path>' is larger than 16 KiB.
  error: The TLS certificate '<path>' is larger than 64 KiB.
  error: The TLS key '<path>' is larger than 64 KiB.
  ```

- 同じデータフォルダーで、別の `elm-server` が動いている。メッセージは次のとおり。

  ```text
  error: Another elm-server is running on the data folder '<folder>': it holds the lock file '<path>'.
  ```

  - そのサーバーを止めるか、このサーバーに専用の `dataDirectory` を指定する。
  - Windows では、バックアップやウイルス対策のスキャンなど、ほかのプログラムが `server.lock` を開いているあいだも、同じ行になる。そのときは、サーバーをもう一度起動し、そのプログラムの対象から `server.lock` を外す（対象から外すファイルは、[データフォルダー](#データフォルダー)に挙げている）。
  - ファイルのロックが効かない場所（[データフォルダー](#データフォルダー)を参照）では、2 つ目のサーバーは代わりに次の行で止まる。

    ```text
    error: Another elm-server is running on the data folder '<folder>': its administration socket '<path>' accepts connections.
    ```

- ロックファイル `server.lock` を開けない。ほかのプログラムがファイルを開いているとき（上の項目）は除く。権限がない、ディスクがいっぱい、ファイルシステムが読み取り専用、といったときだ。メッセージは次のとおり。

  ```text
  error: The lock file '<path>' cannot be opened: <reason>
  ```

  原因は、行の最後の理由に出る。サーバーのユーザーがデータフォルダーに書き込めることと、`server.lock` がファイルであることを確かめる。
- `admin.sock` のパスにあるものを、使うことも消すこともできない。その名前のフォルダーがある場合などだ。メッセージは次のとおり。

  ```text
  error: The administration socket '<path>' cannot be used: <reason>
  ```

  そのパスにあるものを消して、サーバーをもう一度起動する。
- 設定で指定したファイル（ルート鍵、サーバーライセンス、TLS 証明書）を読めないか、有効でない。
- TLS 証明書に拡張キー使用法（証明書を使ってよい用途の一覧）があり、その中にサーバー認証（`1.3.6.1.5.5.7.3.1`。OpenSSL では `TLS Web Server Authentication`、Windows では `Server Authentication` と表示される）がない。
- TLS 証明書のファイルで、サーバーの証明書のあとにある証明書が CA の証明書ではない。メッセージは、ファイルの中で何枚目かと、そのサブジェクトを示す。

  ```text
  error: The TLS certificate '<file>' cannot be used by a server: its certificate 2 (CN=…) is not a CA certificate.
  ```

- Windows で、サーバーが TLS 証明書のファイルの中間 CA の証明書を送らなかった。または、送っているかを確かめられなかった。2 つのメッセージと対処は[確認で起動が止まるとき](#確認で起動が止まるとき)にある。
- サーバーライセンスの検証に失敗した。`error:` のあとのメッセージは、失敗した確認のエラーコードで始まる。たとえば、別のインストール鍵に紐付いたライセンスでは次のようになる。

  ```text
  error: ELM_WRONG_INSTALLATION: The server license does not verify: The license is bound to another installation key. This server's installation key is <thumbprint>.
  ```

  すべてのコードは[エラーコード](error-codes.md)に挙げている。
- `service.url` を設定しているのに、サーバーライセンスを書き込めない。
- 借用の記録が壊れているか、読み書きできない。
- 利用ログを書き込めない。
- 管理者トークンを書き込めない。メッセージは次のとおり。

  ```text
  error: The administrator token in '<folder>' cannot be created or read.
  ```

  Windows では、サーバーが起動するときに、ほかのプログラムが `admin.token` を 2 秒より長く開いたままにしていても、こうなる。そのときは次のようにする。

  1. サーバーをもう一度起動する。
  2. 繰り返すなら、ウイルス対策のスキャンなど、ファイルを開いているプログラムの対象から `admin.token` を外す。
- `listen` のアドレスか、ソケットのファイルで待ち受けられない。原因は次のどれかだ。
  - ほかのプログラムがそのポートを使っている。
  - そこで待ち受ける権限がない。
  - このマシンにそのアドレスがない。
  - データフォルダーのファイルシステムにソケットのファイルを置けない。

  最後の行は次のとおり。

  ```text
  error: elm-server cannot listen on <listen> and <socket path>: <reason>
  ```

  `listen` の URL を、サーバーが読んだとおりに `/` で終わる形で示し、`admin.sock` の絶対パスを示す。

終了コード 2 になるのは、次のどれかのときだ。

- 不明な引数がある。
- パスのない `--config` がある。
- 設定ファイルがない、読めない、64 KiB より大きい、または有効でない。
- 値の形が正しくないか、範囲の外にある。たとえば、`listen` がアドレスでないときや、`rateLimit.perIp` が 10000 より大きいときだ。
- `product` がない。
- `log.usage` が空か、ファイルを指していない。
- 設定ではない [`admin.listen`](#admin) に値がある。

パスの設定のうち、空のときに終了コード 2 になるのは `log.usage` だけだ。`dataDirectory`、`license`、`tls.certificate`、`tls.key` が空のときと、信頼の設定の誤り（ルート公開鍵がない、`trust.rootKeys` か `trust.revokedKeyIds` に空の項目がある、など）は、終了コード 1 になる（上を参照）。

## 設定の渡し方

- 設定は、JSON の設定ファイル、環境変数、またはその両方で渡す。ファイルは `--config` で渡す。

  ```text
  elm-server --config /etc/elm-server/settings.json
  ```

- `--config` がなければ、`elm-server` は環境変数だけを読む。
- 環境変数は、ファイルにある同じ設定より優先する。空の値を設定した環境変数は、設定されていないものとして扱う。ただ 1 つの例外は `ELM_TLS_PASSWORD` で、空の値は空のパスワードとして使う。
- ファイルは 64 KiB までだ。ファイルが知らないキー（たとえばつづりを間違えたキー）はエラーになる。キーの名前は大文字と小文字を区別する。
- `--config` や設定（`license`、`dataDirectory`、`trust.rootKeys`、`tls.certificate`、`tls.key`）に書いた相対パスは、`elm-server` のプロセスの作業フォルダー、つまりサーバーを起動したフォルダーからの相対パスだ。
  - 設定ファイルのフォルダーや実行ファイルのフォルダーからの相対パスではない。
  - ただ 1 つの例外は `log.usage` で、その相対パスは `dataDirectory` の下を指す。
  - Windows サービスの作業フォルダーは運用者が選べない。そのため、Windows サービスでは、`--config` とこれらの設定を絶対パスで書く（[Windows サービス](#windows-サービス)）。
- 設定にエラーがあると、`elm-server` は起動する前に止まり、`error:` と理由を表示する。終了コードは[コマンドラインと終了コード](#コマンドラインと終了コード)にある。
- サーバーが設定を読むのは、起動するときだけだ。[`elm server reload`](elm-cli.md#elm-server-reload) は、動いているサーバーに、同じ `license` のパスからサーバーライセンスのファイルを読み直させる。それ以外のものは読み直さない。どの設定の変更も、次の起動から反映される。
- `borrow.maxDuration` などの期間は、`d.hh:mm:ss` の形で書く。日数、ドット、時、分、秒の順だ。`7.00:00:00` は 7 日、`0.12:00:00` は 12 時間を表す。日数は省略できるので、`12:00:00` も 12 時間になる。

### 環境変数の名前

環境変数の名前は、`ELM_` のあとに設定のパスを大文字にして続け、`.` を `_` に置き換えたものだ。たとえば、`rateLimit.perIp` は `ELM_RATELIMIT_PERIP`、`publicUrls` は `ELM_PUBLICURLS` になる。リストは 1 つの値として書き、要素を `;` で区切る。たとえば `ELM_ALLOW=10.0.0.0/8;192.168.1.0/24` だ。

次の 2 つの環境変数は、この規則に従わない。

| 環境変数 | 中身 |
| --- | --- |
| `ELM_TRUST_ROOT_KEYS` | ベンダーのルート公開鍵の PEM テキスト。ファイルのパスではない。`trust.rootKeys`（ファイルの中、または `ELM_TRUST_ROOTKEYS`）がファイルを 1 つも指定していないときだけ読む |
| `ELM_TLS_PASSWORD` | `tls.certificate` で指定した PKCS#12 ファイルのパスワード。設定ファイルには対応する設定がない。空の値は空のパスワードになる |

**ルート鍵の 2 つの名前:** `ELM_TRUST_ROOTKEYS` は、`trust.rootKeys` と同じくファイルのパスを入れる。`ROOT` と `KEYS` のあいだに `_` がある `ELM_TRUST_ROOT_KEYS` は、PEM テキストそのものを入れる。

## ポート

| 設定 | 既定 | 用途 |
| --- | --- | --- |
| `listen` | `https://0.0.0.0:7070`。すべての IPv4 アドレスのポート 7070 | クライアント。TLS 上のリースのプロトコルに使う |

`elm server` のコマンドが使うローカルの管理 API:

- ポートも設定もない。
- サーバーは、[データフォルダー](#データフォルダー)のソケットのファイル `admin.sock` で待ち受ける。Windows、Linux、macOS のどれでも同じで、そのソケットの上で平文の `http` を使う。
- 接続はマシンの外に出ないので、暗号化しない。接続を守るのは、データフォルダーのアクセス権と管理者トークンだ（[セキュリティモデル](../explanation/security-model.md#顧客の管理者向け)を参照）。
- 接続できるのは、サーバーのマシン上の、データフォルダーを開けるプロセスだけだ。
- [`elm-server` のローカルの管理 API](administration-api.md#elm-server-のローカルの管理-api) を参照。

## 最上位の設定

| 設定 | 環境変数 | 型 | 既定 | 範囲と注意 |
| --- | --- | --- | --- | --- |
| `product` | `ELM_PRODUCT` | 文字列 | なし（必須） | サーバーライセンスの製品 ID。英小文字、数字、`-` からなる 1 から 64 文字。既定の `dataDirectory` の名前にも使う |
| `listen` | `ELM_LISTEN` | URL | `https://0.0.0.0:7070` | サーバーがクライアントを待ち受ける場所。クエリとフラグメントのない `https` の URL。ホストは IP アドレス、`localhost`、`0.0.0.0`、`[::]` のいずれか |
| `publicUrls` | `ELM_PUBLICURLS` | URL のリスト | `listen` から作る | クライアントがサーバーに接続するときの URL。どれもクエリとフラグメントのない `https` の URL。表の下の注意を参照 |
| `license` | `ELM_LICENSE` | ファイルのパス | `elm-server` の実行ファイルと同じフォルダーの `server.elmlic` | サーバーライセンスのファイル。表の下の注意を参照 |
| `allow` | `ELM_ALLOW` | 文字列のリスト | なし | リースのリクエストを許可するエントリー。[アクセスルール](#アクセスルール)を参照 |
| `deny` | `ELM_DENY` | 文字列のリスト | なし | リースのリクエストを拒否するエントリー。[アクセスルール](#アクセスルール)を参照 |
| `dataDirectory` | `ELM_DATADIRECTORY` | フォルダーのパス | Windows では `%ProgramData%\ElasticLM\<product>`、macOS では `/Library/Application Support/ElasticLM/<product>`、Linux では `/var/lib/elasticlm/<product>` | サーバーのデータフォルダー。パスの長さに上限がある。フォルダーはローカルのファイルシステムに置く。[データフォルダー](#データフォルダー)を参照 |

注意:

- `publicUrls`:
  - クライアントのプルーフには、クライアントがプルーフを送った先の URL が入る。サーバーは、これらの URL のどれかが入ったプルーフだけを受け入れる。
  - DNS の別名など、マシンのホスト名とは違う名前でクライアントがサーバーに接続するときは、その URL をここに入れる。
  - 省略したときは、`listen` のホストが `0.0.0.0` か `[::]` なら `https://<host name>:<port>/` と `https://localhost:<port>/`、それ以外なら `listen` の URL になる。
- `license`:
  - `service.url` を設定したときは、サーバーがこのファイルに書き込めて、そのフォルダーにファイルを作れなければならない。隣に一時ファイルを書くからだ。
  - 実行ファイルのフォルダー（`Program Files` や `/usr/local/bin` の下など）には、書き込めないことが多い。`license` には、データフォルダーの `server.elmlic` のように、実行ファイルとは別の場所のファイルを指定する。
  - サーバーライセンスのファイルを書き込む次のコマンドは、`--license` でそのパスを指定する必要があり、サーバーの設定は読まない。これらのコマンドには、`license` と同じパスを渡す。
    - [`elm server activate`](elm-cli.md#elm-server-activate)
    - [`elm server refresh`](elm-cli.md#elm-server-refresh)
    - [`elm server import`](elm-cli.md#elm-server-import)
- `dataDirectory`: インストール鍵をマシン全体用に保存する同じ製品のアプリは、そのマシンで同じ既定のフォルダーを使う。サーバーには専用のフォルダーを指定する。

### データフォルダー

`elm-server` は、データフォルダーに次のファイルを置く。

| ファイル | 中身 |
| --- | --- |
| `installation.key` | サーバーのインストール鍵。初回の起動時に作る。サーバーライセンスはこの鍵に紐付くので、鍵が新しくなるとサーバーライセンスも新しく要る。Windows では DPAPI で保護する |
| `clock` | 時刻の状態。インストール鍵で署名してあり、サーバーはこれで時計が戻されたことに気づく |
| `activation.json` | サーバーライセンスを更新する `elm-service` から、`elm server activate` か `elm server import` が受け取ったアクティベーション。どちらかのコマンドを実行したあとにだけある。隣の `activation.lock` はロックファイルだ |
| `admin.token` | `elm server` のコマンドが管理 API に送る管理者トークン。表の下の注意を参照 |
| `admin.sock` | ローカルの管理 API のソケットのファイル。表の下の注意を参照 |
| `server.lock` | 同じフォルダーで 2 つ目の `elm-server` が起動しないようにするロックファイル。中身は空。表の下の注意を参照 |
| `borrows-<UTC time>.jsonl` | 借用の記録。[ログ](logs.md#elm-server-の借用の記録)を参照 |
| `usage-<UTC time>.jsonl` | 利用ログ。`log.usage` で別のフォルダーを指定したときは、ここには置かない。[ログ](logs.md#利用ログ)を参照 |

ファイルの注意:

- `admin.token`:
  - サーバーは、起動のたびに新しいトークンを作ってファイルを置き換えるので、前の起動のトークンは拒否される。
  - ファイルは、サーバーが止まったあとも残る。
  - これを読める人は、サーバーを管理できる。
- `admin.sock`:
  - サーバーが動いているあいだ、ここにある。サーバーは止まるときにこれを消す。
  - 強制終了されたサーバーはこれを残し、次の起動が消す。
  - 秘密は入っていない。
- `server.lock`:
  - サーバーが動いているあいだ開いたままにする。
  - サーバーが止まったあとも残る。
  - サーバーが動いているあいだは消さないこと。

バックアップとほかのプログラム:

- フォルダーは、`admin.sock`、`server.lock`、`admin.token` を除いてバックアップする。初めの 2 つは中身を持たず、トークンはサーバーが起動のたびに作り直すからだ。
- フォルダーをウイルス対策でスキャンするときも、同じ 3 つのファイルを対象から外す。
- Windows では、サーバーが動いているあいだに `admin.sock` や `server.lock` を読もうとしたプログラムは、エラーになる。

データフォルダーと `admin.token` を読めるユーザー:

- Linux と macOS: サーバーのユーザーと root だけ。サーバーは、フォルダーをモード `0700` で、`admin.token` をモード `0600` で作る。
- Windows: サーバーのユーザー、Administrators グループ、SYSTEM だけ。サーバーは、この 3 つだけにアクセスを許すアクセス制御リストを付けてフォルダーを作る。`admin.token` は DPAPI で、1 人のユーザーではなくマシンに対して保護する。
- ここでいうサーバーのユーザーは、サーバーを起動してフォルダーを作ったユーザーだ。サーバーがアクセスを許すのは、このアカウントだ。
- `admin.sock` に接続できるのも、同じユーザーだけだ。
- サーバーは、これらのユーザー以外が所有しているか、読めるか、変更できる既存のフォルダーは使わない。何を直せばよいかを示すメッセージを出して止まる。

データフォルダーは、ローカルのファイルシステムに置く。`server.lock` のファイルのロックがあるので、2 つ目のサーバーはそのフォルダーでは起動しない。Linux と macOS では、次のときにこのロックが効かない。

- ファイルシステムにファイルのロックがないとき。ネットワークファイルシステムの一部にはこれがない。
- サーバーの環境で、環境変数 `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` が `1` か `true` のとき。この変数は設定しない。

ロックが効かない場所では、1 つのフォルダーでほぼ同時に起動した 2 つのサーバーが、どちらも動くことがある。そうなると、`elm server deactivate` が、動いているサーバーを止まっていると判断することがある。

データフォルダーのパスには、UTF-8 のバイト数で上限がある。

| 上限 | Windows と Linux | macOS |
| --- | --- | --- |
| `admin.sock` の絶対パス | 107 バイトまで | 103 バイトまで |
| データフォルダー自体の絶対パス | 96 バイトまで | 92 バイトまで |

- 既定のフォルダーは、Windows と Linux では、どの製品 ID でも上限に収まる。macOS では、製品 ID が 53 文字までのときだけ収まる。
- ファイル名 `admin.sock` とその前の区切り文字が 11 バイトを使う。
- ASCII 以外の文字は、1 文字で 2〜4 バイトを使う。
- 相対パスの `dataDirectory` は、先に作業フォルダーからの絶対パスに直す。
- パスがこれより長いと、サーバーは起動せず、終了コード 1 で終わる。`elm server` のコマンドは、同じメッセージを出して、終了コード 2 で止まる。
- macOS で、製品 ID が 53 文字より長いサーバーには、パスの短い `dataDirectory` が要る。`--product` は既定のフォルダーを指すので、そのサーバーに対する `elm server` のコマンドには `--data` が要る。

データフォルダーを移すとき:

- インストール鍵はデータフォルダーの中にある。そのため、新しい空のフォルダーで起動したサーバーは新しい鍵を作り、サーバーライセンスはその鍵と合わない。
- 移したデータフォルダーは、新しいパスでも、サーバーが受け付けるものでなければならない（[サーバーが受け付けるフォルダー](#サーバーが受け付けるフォルダー)）。
- フォルダーをコピーすると、コピーは新しい場所のアクセスを受け継ぐので、サーバーはそれを使わない。
- `admin.sock`、`admin.token`、`server.lock` は移さなくてよい。

### サーバーが受け付けるフォルダー

- サーバーは、データフォルダーを使う前に確かめる。`elm` の[サーバーライセンスのコマンド](elm-cli.md#サーバーライセンスのコマンド)も同じように確かめる。
- インストール鍵をマシンスコープに置くアプリも、同じようにフォルダーを確かめる（理由は[鍵の保存場所](../explanation/devices-and-proofs.md#鍵の保存場所)にある）。
- 確認を通らないフォルダーでは、サーバーは終了コード 1 で止まり、次で始まる行を出す。

  ```text
  error: The folder '<folder>' is not safe for secrets
  ```

- 下の規則の「サーバーのユーザー」は、確認のときにサーバーやコマンドを実行しているユーザーを指す。

規則:

- Windows:
  - フォルダーの所有者が、サーバーのユーザー、Administrators グループ、SYSTEM のどれか。
  - フォルダーのアクセス制御リストが、ほかの誰にもアクセスを許さず、親フォルダーから継承していない。
  - その上のすべてのフォルダー（ドライブのルートまで）の所有者が、これらのどれかか、`C:\` の所有者である TrustedInstaller。
  - 上のどのフォルダーも、ほかの誰にも、中のものの削除、名前の変更、アクセスの変更を許さない。中にフォルダーを作ることを許すのはかまわない。`C:\` と `C:\ProgramData` は、それを許している。
- Linux と macOS:
  - フォルダーの所有者がサーバーのユーザーか root で、グループとほかのユーザーにアクセスを許さない（モード `0700` など）。
  - その上のすべてのフォルダー（`/` まで）の所有者がサーバーのユーザーか root で、グループにもほかのユーザーにも書き込めない。`/tmp` のスティッキービットがあっても、これは変わらない。
- macOS では、さらに次も要る。
  - フォルダーの拡張 ACL（`chmod +a`）のどの項目も、ほかの誰かに中へのアクセスを許さない。
  - 上のフォルダーのどの項目も、ほかの誰かに、中のものの削除、名前の変更、アクセスの変更を許さない。あとで作られるものだけが受け継ぐ項目は、上のフォルダーでは数えない。
- どの OS でも:
  - パスがシンボリックリンクやジャンクションを通るときは、行き着く先のフォルダーとその上のすべてのフォルダーも、同じように確かめる。確かめたあと、サーバーは行き着く先のフォルダーを使う。
  - フォルダーはローカルのディスクになければならない。
    - Windows では、UNC のパス（`\\server\share\…`）とネットワークドライブを断り、そこへ行き着くリンクも断る。
    - Linux と macOS では、ファイルシステムの種類を .NET に尋ねる。NFS、SMB と CIFS、FUSE のファイルシステム（sshfs を含む）、autofs、aufs、ecryptfs、9p（WSL 2 の `/mnt/c`）はネットワークのものなので断る。
    - erofs、bcachefs、virtiofs のように、.NET が種類を知らないファイルシステムも断る。
    - ext4、xfs、btrfs、zfs、APFS、tmpfs は通る。

データフォルダーは、サーバーに作らせるか、サーバーのユーザーで作る。別のアカウントが作ったフォルダーは、上の規則に合うときだけ通る。

- Linux と macOS では、所有者がサーバーのユーザーか root で、モードがグループとほかのユーザーに何も許さないことだ。
- Windows では、アクセス制御リストにあるのが、サーバーのユーザー、Administrators グループ、SYSTEM だけであることだ。
- サーバーと `elm server` のサーバーライセンスのコマンドは、フォルダーを作るとき、実行しているアカウントをアクセス制御リストに入れる。
- そのため、ある管理者が実行して作ったフォルダーは、別のアカウントで動くサーバーには断られる。サーバーを動かすアカウントが、フォルダーを作ったアカウントと同じとは限らない。

### アクセスルール

`allow` と `deny` のエントリーは、次のいずれかだ。

| エントリー | 一致するもの |
| --- | --- |
| IP アドレス（`192.168.1.20` など） | そのアドレス |
| CIDR の範囲（`10.0.0.0/8` など） | 範囲内のすべてのアドレス |
| `host:<name>` | クライアントが送るホスト名。大文字と小文字を区別しない |
| `user:<name>` | クライアントが送る OS のユーザー名。大文字と小文字を区別する |

- `allow` と `deny` のエントリーは、合わせて 1,000 個までだ。`host:` と `user:` の名前は 1 から 255 文字。
- IP のエントリーは、すべてのリースのリクエストに適用する。
- `host:` と `user:` のエントリーは新しいリースにだけ適用する。
- クライアントがホスト名と OS のユーザー名を送るのは、アプリがこれを有効にしたとき（`LicenseClientOptions` の `SendClientInfo`。C では `send_client_info`）だけだ。既定では無効になっている。
- これらの名前はクライアントが自分で名乗るもので、サーバーは確かめられない（[フローティングライセンス](../explanation/floating-licenses.md#顧客の管理者にできることできないこと)を参照）。
- 種類（IP、ホスト、ユーザー）ごとに、`deny` のエントリーに一致するか、その種類の `allow` のエントリーがあってどれにも一致しないとき、リクエストを拒否する。ホスト名やユーザー名のない新しいリースは、`host:` と `user:` のどのエントリーにも一致しない。
- リクエストは、適用するすべての種類を通らなければならない。1 つの種類で拒否されれば、リクエストは拒否される。
- 拒否したリクエストには、`403` と `ELM_FORBIDDEN` を返す。

1 つの種類での確かめ方:

```mermaid
flowchart TD
    Request["リースのリクエスト"] --> Deny{"この種類の deny のエントリーに一致するか"}
    Deny -- "はい" --> Refused["拒否: 403 と ELM_FORBIDDEN"]
    Deny -- "いいえ" --> HasAllow{"この種類の allow のエントリーがあるか"}
    HasAllow -- "いいえ" --> Passes["この種類では拒否しない"]
    HasAllow -- "はい" --> AllowMatch{"allow のエントリーのどれかに一致するか"}
    AllowMatch -- "いいえ" --> Refused
    AllowMatch -- "はい" --> Passes
```

## `rateLimit`

| 設定 | 環境変数 | 型 | 既定 | 範囲と注意 |
| --- | --- | --- | --- | --- |
| `rateLimit.perIp` | `ELM_RATELIMIT_PERIP` | 整数 | `20` | 1 つの送信元（IPv4 アドレス、または IPv6 の /64）からの 1 秒あたりのリクエスト数。1 から 10000。表の下の注意を参照 |

`rateLimit.perIp` の注意:

- 上限を超えたリクエストには `429` と `ELM_RATE_LIMITED` を返す。
- `elm-server` は `X-Forwarded-For` を読まない。そのため、リバースプロキシや NAT の内側にあるクライアントは、すべて 1 つの送信元として数える。

## `trust`

| 設定 | 環境変数 | 型 | 既定 | 範囲と注意 |
| --- | --- | --- | --- | --- |
| `trust.rootKeys` | `ELM_TRUST_ROOTKEYS` | ファイルのパスのリスト | なし（必須） | ベンダーのルート公開鍵の PEM ファイル。サーバーライセンスの鍵証明書を、この鍵で確かめる。各ファイルは 16 KiB までで、鍵がおよそ 90 個入る。ファイルの代わりに、`ELM_TRUST_ROOT_KEYS`（2 つ目の `_` に注意）に PEM テキストを入れてもよい。どちらもなければ、サーバーは起動しない |
| `trust.revokedKeyIds` | `ELM_TRUST_REVOKEDKEYIDS` | 文字列のリスト | なし | サーバーがもう信頼しない鍵 ID（`kid`） |

## `tls`

| 設定 | 環境変数 | 型 | 既定 | 範囲と注意 |
| --- | --- | --- | --- | --- |
| `tls.certificate` | `ELM_TLS_CERTIFICATE` | ファイルのパス | なし。サーバーが起動のたびに、インストール鍵で自己署名証明書を作る | サーバーの TLS 証明書。64 KiB まで。表の下の注意を参照 |
| `tls.key` | `ELM_TLS_KEY` | ファイルのパス | なし | PEM の `tls.certificate` に対応する PEM の秘密鍵。64 KiB まで |

`tls.certificate` の注意:

- `tls.key` を設定したときは、PEM の証明書にする。
- `tls.key` を設定しないときは、PKCS#12 ファイルにする。そのパスワードは `ELM_TLS_PASSWORD` に入れる。設定しなければパスワードなしになる。
- 証明書には秘密鍵が含まれていなければならない。
- 拡張キー使用法があるときは、その中にサーバー認証（`1.3.6.1.5.5.7.3.1`）が含まれていなければならない。

### 中間 CA の証明書

CA が中間 CA でサーバーの証明書に署名しているなら、中間 CA の証明書を同じファイルに入れる。サーバーは自分の証明書と一緒にそれを送る。

証明書の並べ方:

- PEM のファイルでは、サーバーの証明書を最初に、中間 CA をそのあとに並べる。サーバーは `tls.key` を最初の証明書と組み合わせる。
- PKCS#12 のファイルでは、秘密鍵を持つ最初の証明書がサーバーの証明書だ。秘密鍵を持たない証明書が中間 CA になる。
- ルート CA は要らない。ルート CA は、アプリを動かすマシンが自分で信頼していなければならない。

サーバーの証明書のあとにある証明書の条件:

- どれも CA の証明書（基本制約で CA とされた証明書）でなければならない。そうでなければサーバーは起動しない（終了コード 1）。
- サーバーの証明書からルートへつながらない中間 CA は、サーバーがメッセージを出さずに外す。

#### サーバーがチェーンを組む方法

- サーバーは起動のときに、これらの証明書から証明書チェーンを組む。そのとき、システムの証明書ストアと、証明書に書かれたアドレス（Authority Information Access）も使う。
- サーバーのマシンが知っているルートまでチェーンが届かないと、足りない証明書をダウンロードしようとする。
- それらのアドレスからレスポンスが返らないネットワークでは、ファイルに中間 CA がなくても起動が遅くなる。Linux では 15 秒ほど遅くなった。Windows と macOS では測っていない。
- Linux では、サーバーは自分の証明書に書かれた OCSP レスポンダーにも証明書の状態を問い合わせ、証明書と一緒に送る（OCSP ステープリング）。

#### Windows の証明書ストア

- 証明書ストアだけでチェーンを組めないとき、.NET が中間 CA を、中間証明機関の証明書ストアに入れ、そのまま残す。使うのはマシンのストアか、そうでなければサーバーのユーザーのストアだ。
- Windows は、そのストアにある中間 CA しか送らない。
- それでもマシンが信頼するルートまでチェーンが届かないと、.NET はチェーンの最後の証明書も同じストアに入れる。ファイルやダウンロードから得た、マシンが信頼していないルートである。
- そのストアに入った証明書があっても、ルートを含めて、信頼されるものは増えない。
- サーバーのユーザーがどちらのストアにも書き込めなければ、Windows は中間 CA を送れず、サーバーは起動しない（[確認で起動が止まるとき](#確認で起動が止まるとき)を参照）。

#### Windows での起動時の確認

Windows は、サーバーの証明書と一緒にどの証明書を送るかを、次のように決める。

- プロセスの最初の TLS ハンドシェイクで決め、ふつうはプロセスが終わるまで変えない。
- そのときにほかのプログラムが証明書ストアを書き換えていると、Windows が中間 CA を送らないことがある。
- Windows がそのときのストアから送る証明書を決め直すのは、次のときだけだ。
  - サーバーの証明書かファイルの中間 CA が期限（いちばん早い `NotAfter`）を過ぎたあと。
  - .NET が TLS の設定のキャッシュから使われていないものを捨てるとき。サーバーでそれを起こす方法は知られていない。
- サーバーが動いている間は、中間 CA を中間証明機関の証明書ストアから消さない。

そのため、ファイルに中間 CA があると、サーバーは Windows で起動するたびに、送る証明書を確かめる。

1. 待ち受けを始めた直後に、自分の `listen` のアドレスへ TLS で 1 回接続する。`listen` が `0.0.0.0` か `[::]` のときは、ループバックアドレスへ接続する。
2. 送られてきた証明書を読み、リクエストを送らずに接続を閉じる。
3. サーバーのチェーンに入る中間 CA が送られていなければ、サーバーは終了コード 1 で止まる。
4. その接続が失敗するか、10 秒以内に証明書が届かなければ、サーバーはやはり終了コード 1 で止まる。

```mermaid
flowchart TD
    Start{"Windows で、ファイルに中間 CA があるか"} -- "いいえ" --> Serve["サーバーがリクエストに答える"]
    Start -- "はい" --> Listen["サーバーが待ち受けを始める。まだリクエストには答えない"]
    Listen --> Connect["自分の listen のアドレスへ TLS で 1 回接続する"]
    Connect --> Answer{"10 秒以内に証明書が届いたか"}
    Answer -- "いいえ: 接続の失敗か時間切れ" --> NoAnswer["終了コード 1 で止まる: 確認に答えが得られなかった"]
    Answer -- "はい" --> Missing{"サーバーのチェーンの中間 CA が欠けているか"}
    Missing -- "はい" --> Left["終了コード 1 で止まる: Windows が中間 CA を送らなかった"]
    Missing -- "いいえ" --> Serve
```

確認の間:

- 確認は、サーバーが待ち受けを始めてから終わるまで続く。ふつうは数十ミリ秒、長くても 10 秒だ。
- この間に接続したアプリは、中間 CA のないサーバーの証明書を受け取ることがある。
- この間、サーバーはリクエストに答えず、まだ待ち受けていないときと同じように接続を切る。そのため、そのあと止まったサーバーは、そのリクエストについて何もしていない。
- サーバーがこの確認をするのは、Windows で起動するときだけだ。

#### 確認で起動が止まるとき

中間 CA が送られていなければ、サーバーはその証明書を示して止まる。

```text
error: Windows left the intermediate CA certificate <subject> (thumbprint <thumbprint>) of the TLS certificate '<file>' out of the first TLS handshake, and what that handshake sent stays for as long as this process runs. Start again; if this happens at every start, add the certificate to the machine's Intermediate Certification Authorities store.
```

- 足りない証明書が複数あれば、メッセージはそれぞれを `and` でつないで示し、最後は `add these certificates` になる。
- Windows が同じ CA の別の証明書（サブジェクトと鍵が同じで、サーバーの現在の時刻に有効なもの。ストアにある、更新された証明書など）を送っていれば、その中間 CA は送られたものとして扱う。その証明書でアプリがチェーンを受け入れるかは、アプリの側の確認で決まる。

接続が失敗するか、10 秒以内に証明書が届かなければ、メッセージは次のとおり。

```text
error: The check that Windows sends the intermediate CA certificates of the TLS certificate '<file>' did not get an answer: the TLS handshake with <address> <what happened>.
```

`<what happened>` は次のどれかだ。

- `failed`
- `failed (socket error <name>)`
- `did not finish within 10 seconds`

対処:

1. サーバーを起動し直す。
2. また止まるなら、次の表で原因を探す。

| メッセージ | 原因 | 対処 |
| --- | --- | --- |
| `Windows left … out of the first TLS handshake` | サーバーのユーザーがどちらのストアにも書き込めず、Windows が中間 CA を持てない。起動のたびにこうなるなら、最も考えられる原因だ | 管理者が、中間 CA の証明書を、コンピューターの中間証明機関の証明書ストア（ユーザーのストアではなく、ローカルコンピューターのストア）に入れる |
| `… did not get an answer …` | Windows の設定でクライアント側の TLS のバージョンが無効になっていて、サーバー自身の接続がサーバーの受け付けるバージョンを出せない | 起動のたびにこうなるなら、そのマシンで、サーバー自身のアドレスへの TLS 接続を妨げるものを探す。この設定は、考えられる原因の 1 つだ |
| `… did not get an answer …` | ループバックアドレスの TLS 接続にプログラムが割り込む（一部のセキュリティソフトなど） | 起動のたびにこうなるなら、そのマシンでそのようなプログラムを探す。これも考えられる原因の 1 つだ |
| `… did not get an answer …` | 別のプログラムが Windows の証明書ストアに証明書を大量に足したり消したりしている。表の下の注意を参照 | そのプログラムが終わってから、サーバーを起動し直す |

最後の行の注意: テストでは、ユーザーの中間証明機関の証明書ストアで約 300 件の証明書を足したり消したりし続けると、ループバックアドレスの TLS のハンドシェイクに数十秒かかるか、切られた。

## `borrow`

| 設定 | 環境変数 | 型 | 既定 | 範囲と注意 |
| --- | --- | --- | --- | --- |
| `borrow.maxDuration` | `ELM_BORROW_MAXDURATION` | 期間 | ライセンスにある上限 | このサーバーが許す借用の最長期間。`d.hh:mm:ss`（日数、続けて時、分、秒）の形で書き、`7.00:00:00` は 7 日だ。1 秒から 100 年まで |
| `borrow.reserve` | `ELM_BORROW_RESERVE` | 整数 | `0` | 機能ごとに、借用に回さずに残しておくシートの数。0 から 1000000 |

## `log`

| 設定 | 環境変数 | 型 | 既定 | 範囲と注意 |
| --- | --- | --- | --- | --- |
| `log.usage` | `ELM_LOG_USAGE` | ファイルのパス | `usage.jsonl` | 利用ログ。ファイルを指していなければならない。表の下の注意を参照 |

`log.usage` の注意:

- ファイルの名前は、このパスのフォルダーと拡張子を除いたファイル名から決まる。既定では `usage-<UTC time>.jsonl` になる。時刻の形は[ログ](logs.md#利用ログ)にある。
- サーバーの起動のたびと、UTC で日付が変わるたびに、新しいファイルを始める。
- 相対パスは `dataDirectory` の下とみなす。

## `admin`

`elm-server` に `admin` の設定はない。ローカルの管理 API は、ソケットのファイルで待ち受ける（[ポート](#ポート)を参照）。

- 設定ファイルの `admin.listen` に `null` 以外の値があるか、`ELM_ADMIN_LISTEN` が空でないと、サーバーは起動せず、次のメッセージと終了コード 2 で止まる。

  ```text
  error: admin.listen is no longer a setting: the administration API listens on the socket file admin.sock in the data folder. Remove admin.listen (ELM_ADMIN_LISTEN).
  ```

- `admin` の下のほかのキーは、不明なキーとして扱う。

## `service`

| 設定 | 環境変数 | 型 | 既定 | 範囲と注意 |
| --- | --- | --- | --- | --- |
| `service.url` | `ELM_SERVICE_URL` | URL | なし。サーバーライセンスのトークンを自動では更新しない | サーバーライセンスのトークンを更新する `elm-service`。`https` の URL、またはループバックアドレスの `http` の URL。設定したときは、サーバーは起動時に、`license` のファイルの隣にファイルを作れるかを確かめる |

## Windows サービス

`elm-server` は Windows サービスとして動ける。サービスコントロールマネージャーから起動されると、起動と停止をそこに知らせる。それ以外は、ターミナルで起動したときと同じように動く。

```mermaid
sequenceDiagram
    participant SCM as サービスコントロールマネージャー
    participant Server as elm-server
    participant Log as Application のイベントログ
    SCM->>Server: 起動
    Server-->>SCM: サービスが動いている
    Server->>Server: 待ち受けを始め、TLS 証明書のファイルに中間 CA があれば、それが送られるかを確かめる
    alt 待ち受けられないか、確認で起動が止まる
        Server->>Log: 理由をイベント ID 50 で書く
        Note over SCM: サービスは、動いたあとで終わったように見える
    else サーバーが動く
        SCM->>Server: 停止
        Server->>Server: 待ち受けをやめ、利用ログと借用の記録に server.stopped を書いて署名する
        Server-->>SCM: サービスが止まった（遅くとも 30 秒で）
    end
```

- 起動:
  - サーバーは、待ち受けを始める前に、サービスが動いていることを知らせる。
  - そのあとで起動が失敗することがある。待ち受けられないときと、Windows が中間 CA の証明書を送るかの確認で起動が止まるときだ。そのとき、サービスは、動いたあとで終わったように見える。
  - それより前に失敗する起動（サーバーライセンスがないときなど）は、サービスが動いていることを知らせる前に止まる。
  - どちらの場合も、理由は、イベントログのイベント ID 50 にある（[ログ](logs.md#windows-サービスとしての-elm-server)）。
- 停止:
  - サービスの停止は、終了コード 0 のふつうの停止だ。
  - サーバーは待ち受けをやめ、利用ログと借用の記録に `server.stopped` を書いて署名する。そのあとで、サービスが止まったことを知らせる。
  - これに 30 秒より長くかかると、サーバーは 30 秒で停止を知らせ、閉じる処理を続ける。プロセスはそのあといつ終わってもおかしくない。
  - Windows のシャットダウンのときは、`HKLM\SYSTEM\CurrentControlSet\Control` の下のレジストリの値 `WaitToKillServiceTimeout` の時間のうちに止まらないサービスを、Windows が終わらせることがある。
  - そのように終わらされたサーバーは `server.stopped` を書いていないことがある。そのときは次の起動が、クラッシュのあとと同じく、前の実行のリースを待つ（[フローティングライセンス](../explanation/floating-licenses.md)）。
- アカウント:
  - サービスは、アカウントを指定しないときに使われる LocalSystem か、通常のユーザーアカウントで動かす。
  - 仮想サービスアカウント（`NT SERVICE\<name>`）や LocalService で動くサーバーは、そのアカウントをデータフォルダーのアクセス制御リストに入れる。そのアカウントでサインインして `elm` の[サーバーライセンスのコマンド](elm-cli.md#サーバーライセンスのコマンド)を実行することは、誰にもできない。[Windows のアカウント](elm-cli.md#windows-のアカウント)を参照。
- LocalSystem での最初の起動:
  1. サービスを起動し、データフォルダーをサービスに作らせる。サーバーライセンスがなければ、サービスはフォルダーとインストール鍵を作り、終了コード 1 で止まる。
  2. 鍵のサムプリントとマシンフィンガープリントを示す行を、イベントログで読む。
  3. サーバーライセンスを手に入れる。たとえば「管理者として実行」で開いたターミナルで `elm server activate` を実行する。
  4. サービスをもう一度起動する。

  フォルダーの注意:
  - サービスが作るフォルダーのアクセス制御リストにあるのは、Administrators グループと SYSTEM だけだ。そのため、管理者は「管理者として実行」で開いたターミナルから、そのフォルダーに対してサーバーライセンスのコマンドを実行できる。
  - `elm server` のコマンドや、ターミナルで起動した `elm-server` のように、管理者が実行して先に作ったフォルダーは、アクセス制御リストに、代わりにその管理者を入れる。サーバーはそのフォルダーを断る（[サーバーが受け付けるフォルダー](#サーバーが受け付けるフォルダー)）。
- 通常のユーザーアカウントで動かすとき:
  - そのアカウントに「サービスとしてログオン」の権利が要る。
  - そのアカウントはイベントソース `elm-server` を登録できないので、管理者が先に登録しておく。
  - サービスが作るデータフォルダーは、アクセス制御リストにそのアカウントを入れる。そのため、サーバーライセンスのコマンドは、管理者のターミナルからではなく、そのアカウントで実行する。
  - この形は CI で確かめていない。CI は、サービスを LocalSystem でだけ動かす。
- パス: `--config` と、設定に書くすべてのパスを、絶対パスで書く。
- ログ: 運用ログと起動のエラーは、Application のイベントログに、ソース `elm-server` で書く（[ログ](logs.md#windows-サービスとしての-elm-server)）。

## 例

```json
{
  "product": "acme-cad",
  "listen": "https://0.0.0.0:7070",
  "publicUrls": ["https://licenses.example.com:7070/"],
  "license": "/etc/elm-server/server.elmlic",
  "trust": {
    "rootKeys": ["/etc/elm-server/acme-root.pem"]
  },
  "allow": ["10.0.0.0/8"],
  "rateLimit": {
    "perIp": 50
  },
  "borrow": {
    "maxDuration": "7.00:00:00",
    "reserve": 2
  }
}
```
