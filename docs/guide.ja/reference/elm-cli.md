---
sidebar_position: 1
---

# elm コマンドリファレンス

このページは、ベンダーと管理者が使うコマンドラインツール `elm` の、すべてのコマンドとオプションをまとめたものだ。使うコマンドがすでにわかっているときに調べるためのページだ。鍵、証明書、ライセンスファイル、サーバーとは何かについては、先に[概要](../explanation/overview.md)と[トラストチェーン](../explanation/trust-chain.md)を読むこと。

`elm` がすることは次のとおりだ。

- 鍵を作って証明する。
- ライセンスファイルを発行・検証する。
- 同じマシン上のオンプレミスのライセンスサーバーを管理する。
- `elm-service` の管理 API を呼び出す。
- オフラインのリクエストファイルをサービスに渡す。
- `elm-service` のシークレットのファイルを作る。ノンスのシークレットと、管理画面のサインインの鍵暗号化鍵だ。
- 署名付きのログを検証する。

## 共通の動作

### 書式

```text
elm <group> <command> [arguments] [options]
```

グループは `key`、`license`、`server`、`admin`、`offline`、`secret`、`log` だ。オプションは、コマンドのあとにどの順で書いてもよい。複数の値をとるオプションは繰り返して書く（`--feature A --feature B`）。`elm key certify --use` は、カンマ区切りのリストも受け付ける。

どのコマンドも `--help`（`-h` または `-?` でもよい）を受け付け、使い方を表示する。`elm --version` は `elm` のバージョンを表示する。

#### 日付と時刻

日付や時刻（`--expires`、`--not-before`、`--feature` の `exp=`）は ISO 8601 で書く。

- 時刻のない日付は、UTC の 0 時とみなす。
- オフセットのない時刻は、UTC とみなす。

#### 製品 ID

製品 ID（`--product`）は、英小文字、数字、`-` からなる 1 から 64 文字で、たとえば `example-editor` のように書く。

- `elm-service` での製品の `code` であり、`elm-server` の設定 `product` でもある。
- `ElasticLM.Client`、`elm-server`、`elm-service` は、これ以外の形を受け付けない。
- `elm server` のコマンドは、この ID でサーバーのフォルダーを探す。
- `elm license issue` は形を確かめないが、製品 ID がこれ以外の形のライセンスは、この 3 つでは使えない。

#### エラーと警告

エラーは、`error:` で始まる 1 行として標準エラー出力に書く。警告は `warning:` で始まる。

次の場合は、エラーの行に続けて `Run 'elm --help' for usage.` を書き、終了コード 2 で終わる。

- 不明なコマンドやオプションがある。
- 必須のオプションがない。
- ファイルかフォルダーのパスを受け取るオプションか引数が、空か空白だけである。

不明な語について、`elm server activate` と `elm server activate-request` は例外になる。[サーバーライセンスのライセンスキー](#サーバーライセンスのライセンスキー)を参照。

#### 外から来た文字

`elm` は、外から来た文字をテキストで書くとき、制御文字を `\uXXXX` に置き換える（ESC なら `\u001B`）。そのままだと、ターミナルの表示（色、すでに書いた行、ウィンドウのタイトルなど）を変えられてしまう。

外から来た文字とは、次のものだ。

- サーバー、`elm-service`、ID プロバイダーのレスポンスにある文字。
- ファイルとファイル名にある文字。ファイルは、`elm license inspect` が示すライセンスファイルのヘッダーと、`elm log verify` が報告するログのファイルとその名前である。
- メッセージの中に入った、こうした文字。エラーのレスポンスの detail や、問題の行のファイル名などだ。

置き換えるのは U+0000〜U+001F、U+007F、U+0080〜U+009F である。そのほかの点は次のとおり。

- U+202E（右から左への上書き）や U+2028（行区切り）のような、ほかの見えない文字はそのまま書く。
- `elm admin request` が書く本文では、改行（LF）とタブは残し、復帰（CR）は置き換える。
- もともと `\u001B` という 6 文字だった部分と、置き換えた ESC は、出力では見分けられない。
- `--json` の出力は変えない。これらの文字を、もともと JSON のエスケープで書くからだ。

### `--json`

結果を、テキストではなく JSON で標準出力に書く。`elm server` のコマンドは、管理 API のレスポンスを受け取ったまま書く。このオプションを受け付けるのは次のコマンドだ。

- `elm key root create`
- `elm key signing create`
- `elm key certify`
- `elm license issue`
- `elm license inspect`
- `elm license verify`
- `elm server status`
- `elm server leases`
- `elm server reload`
- `elm server seal`
- `elm server release`
- `elm offline process`
- `elm secret create`
- `elm log verify`

### `--force`

出力先のファイルがすでにあれば上書きする。このオプションがないと、ファイルを上書きすることになるコマンドは終了コード 2 で止まり、何も書かない。このオプションを受け付けるのは次のコマンドだ。

- `elm key root create`
- `elm key signing create`
- `elm key certify`
- `elm license issue`
- `elm server activate-request`
- `elm server refresh-request`
- `elm server deactivate-proof`
- `elm offline process`
- `elm secret create`

### 入力ファイル

`elm` は次のファイルを丸ごと読む。読める大きさには、ファイルごとに上限がある。

| ファイル | 上限 |
| --- | --- |
| ライセンスファイル、鍵のファイル、鍵証明書のファイル、`--trust` のファイル | 64 KiB |
| `elm offline process` の `--in` のファイル | 64 KiB |
| `elm admin request` の `--body` | 64 KiB |
| `elm server import` が読むサービスのレスポンスファイル | 256 KiB |

上限より大きいファイルでは、次の行を出して、終了コード 2 で止まる。

```text
error: The file '<path>' is larger than <limit> bytes.
```

ファイルがないときは、次の行を出して、終了コード 2 で止まる。

```text
error: The file '<path>' does not exist.
```

`elm log verify` のログファイルは、このように読まない。1 行ずつ読み、1 行は 1 MiB までだ。

#### バイトの読み方

- `elm license verify` は、ライセンスファイルのバイトをそのまま検証する。ライセンスファイルを BOM（バイトオーダーマーク）付きの UTF-8 や UTF-16 で保存し直すと、次の行を出し、終了コードは 1 になる。

  ```text
  invalid: ELM_MALFORMED: The license file is not a valid ElasticLM license file.
  ```

- UTF-8 の BOM 付きで保存したファイルも、`elm license inspect` では表示できる。
- `elm admin request` は、`--body` のバイトを BOM も含めてそのまま送る。
- これらのほかのファイルは、UTF-8 のテキストとして読む。先頭に UTF-8 の BOM があれば、除いて読む。

UTF-16 や UTF-32 で保存したファイルなど、UTF-8 として正しくないバイトを含むファイルでは、次の行を出して、終了コード 2 で止まる。

```text
error: The file '<path>' is not UTF-8 text.
```

UTF-8 で保存し直してから、もう一度コマンドを実行する。

### パスフレーズ

`elm` が書く秘密鍵は、どれもパスフレーズで暗号化した PKCS#8 の PEM ファイルだ。

- Linux と macOS では、秘密鍵のファイルをモード `0600` で書く。
- Windows では、ファイルは置いたフォルダーのアクセス権を引き継ぐ。
- `--force` のときは、前のファイルに書き込まずに、新しいファイルで置き換える。そのため、前のファイルのモードやアクセス権は残らず、前のファイルを開いていたプログラムにも新しい中身は見えない。

秘密鍵を読み書きするコマンド（`elm key root create`、`elm key signing create`、`elm key certify`、`elm license issue`）は、パスフレーズを環境変数から読む。

- `--passphrase-env <name>` で変数の名前を指定する。既定は `ELM_KEY_PASSPHRASE` だ。
- 変数が設定されていないか空で、入力が対話的なときは、`elm` がターミナルでパスフレーズを尋ねる。入力した文字は表示しない。新しい鍵では 2 回尋ね、2 つが一致しなければならない。
- 変数が設定されていないか空で、入力がリダイレクトされているときは、コマンドは終了コード 2 で止まる。
- 新しい鍵のパスフレーズは 12 文字以上でなければならない。

### 信頼のオプション

署名を検証するコマンド（`elm license issue`、`elm license verify`、`elm log verify`、`elm server` のサーバーライセンスのコマンド）には、ベンダーのルート公開鍵、つまり[トラストストア](../explanation/trust-chain.md)が必要だ。

- `--trust <file>` で、ルート公開鍵の PEM ファイルを指定する。1 つのファイルに複数の鍵を入れてもよく、オプションを繰り返してもよい。
- `--trust` がないときは、環境変数 `ELM_TRUST_ROOT_KEYS` から鍵を読む。この変数には 1 つ以上の PEM 形式の公開鍵を入れる。`--trust` を指定したときは、この変数は読まない。
- どちらもないときは、コマンドは終了コード 2 で止まる。
- `--revoked <key ID>` で、失効した鍵 ID（`kid`）を指定する。繰り返して書いてもよい。

### 環境変数

| 変数 | 使うコマンド | 意味 |
| --- | --- | --- |
| `ELM_KEY_PASSPHRASE` | `elm key`、`elm license issue` | 秘密鍵のパスフレーズ。`--passphrase-env` で別の変数を指定したときは使わない |
| `ELM_TRUST_ROOT_KEYS` | `--trust` をとるコマンド | PEM 形式のルート公開鍵 1 つ以上。`--trust` を指定しないときに使う |
| `ELM_LICENSE_KEY` | `elm server activate`、`elm server activate-request` | サーバーライセンスのライセンスキー。設定されていないか空のときは、キーを尋ねる |
| `ELM_API_KEY` | `elm admin request`、`elm offline process` | `elm-service` の API キー。設定されていれば、保存したログインの代わりに使う |
| `ELM_SERVICE_URL` | `elm admin request` | `--url` を指定しないときの `elm-service` の URL |
| `ELM_ADMIN_LOGIN` | `elm admin`、`elm offline process` | `elm admin login` のログインを保存するファイル。既定の場所の代わりに使う |

`elm-server` も、設定 [`service.url`](server-configuration.md#service) として `ELM_SERVICE_URL` を読み、この変数は設定ファイルの値より優先される。`elm` と `elm-server` が同じサービスアカウントや同じコンテナのような同じ環境で動くときは、`elm admin request` のためにこの変数を設定すると、`elm-server` がサーバーライセンスのトークンの更新に使うサービスも変わる。

ログインを保存する既定のファイルは次のとおりだ。

- Windows: `%LOCALAPPDATA%\ElasticLM\elm\login`
- Linux: `$XDG_DATA_HOME/elasticlm/elm/login`。`XDG_DATA_HOME` が設定されていなければ `~/.local/share/elasticlm/elm/login`
- macOS: `~/Library/Application Support/ElasticLM/elm/login`

### 終了コード

| コード | 名前 | 意味 |
| --- | --- | --- |
| `0` | 成功 | コマンドが求められたことをした。`elm log verify` は、ログが壊れていなければ、警告があっても 0 を返す |
| `1` | 検証の失敗 | ライセンスファイルやログの検証に失敗した。または、サーバー、`elm-service`、ID プロバイダーがリクエストを拒否したか、エラーを返した |
| `2` | 不正な入力 | 入力が間違っているか足りない（表の下の一覧を参照） |
| `3` | ネットワークのエラー | サーバー、`elm-service`、ID プロバイダーに接続できないか、時間内に答えない。または、レスポンスを使えない（表の下の一覧を参照） |

終了コード `2` は、次のどれかを示す。

- 引数、オプション、値が間違っているか足りない。
- ファイルがない、読めない、大きすぎる、UTF-8 のテキストでない、または `--force` なしで出力先がすでにある。
- パスフレーズ、ライセンスキー、信頼する鍵、資格情報のどれかが見つからない。

終了コード `3` は、次のどれかを示す。

- サーバー、`elm-service`、ID プロバイダーに接続できない。
- リクエストがタイムアウトした。
- `elm server`、`elm offline process`、`elm admin` では、レスポンスを読めないか、レスポンスが `elm` の読むサイズより大きい。

`elm` が[エラーコード](error-codes.md)を表示したときは、終了コードはそのエラーコードで決まる。

| エラーコード | 終了コード |
| --- | --- |
| `ELM_NETWORK_ERROR` | `3` |
| 下の 4 つのメッセージのどれかの `ELM_MALFORMED` | `3` |
| `elm license issue` が、ライセンスを書き出す前に行う検証で出たコード | `2` |
| それ以外のコード。`elm` が自分で行った検証によるものでも、サーバーや `elm-service` のレスポンスによるものでも同じ | `1` |

`ELM_MALFORMED` の次の 4 つのメッセージは、レスポンスが `elm` の読むサイズより大きいことを示す。

| メッセージ | 出るところ |
| --- | --- |
| `The service's answer is larger than the limit.` | サーバーライセンスのコマンド |
| `The service's answer is larger than 262144 bytes.` | `elm offline process` |
| `The server's administration API answered with a body larger than 67108864 bytes.` | `elm server` |
| `The answer of <URL> is larger than 262144 bytes.` | `elm admin login` と、`elm admin request` と `elm offline process` が行う保存したログインの更新 |

`elm` はそのレスポンスを何も読んでいないので、拒否だったのか成功だったのかを判断できない。ほかの `ELM_MALFORMED` は、ファイルが上限より大きいことを示すメッセージのものも含めて、`1` になる。

終了コード `2` は、何かを検証したり送ったりする前に `elm` が自分の入力を確かめた結果だ。メッセージにはコードではなく、問題のある入力の名前が出る。唯一の例外は `elm license issue` だ。このコマンドはライセンスを書き出す前に検証し、その検証で出たコードは `2` になる。そのライセンスは入力から作ったものだからだ。

## elm key

### elm key root create

```text
elm key root create --out <file> [options]
```

ルート鍵を作る。暗号化した秘密鍵のファイルと、その公開鍵のファイルを書き、鍵 ID を表示する。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--out` | ファイルのパス | — | はい | 書き出す、暗号化した秘密鍵のファイル |
| `--public-out` | ファイルのパス | `<out>.pub.pem` | いいえ | 書き出す公開鍵のファイル |
| `--passphrase-env` | 変数名 | `ELM_KEY_PASSPHRASE` | いいえ | パスフレーズを入れた環境変数 |
| `--force` | — | オフ | いいえ | 既存のファイルを上書きする |
| `--json` | — | オフ | いいえ | 結果を JSON で書く |

### elm key signing create

```text
elm key signing create --out <file> [options]
```

署名鍵を作る。暗号化した秘密鍵のファイルと、その公開鍵のファイルを書き、鍵 ID を表示する。`elm key certify` で証明するまで、この鍵で署名したものを検証側は受け入れない。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--out` | ファイルのパス | — | はい | 書き出す、暗号化した秘密鍵のファイル |
| `--public-out` | ファイルのパス | `<out>.pub.pem` | いいえ | 書き出す公開鍵のファイル |
| `--passphrase-env` | 変数名 | `ELM_KEY_PASSPHRASE` | いいえ | パスフレーズを入れた環境変数 |
| `--force` | — | オフ | いいえ | 既存のファイルを上書きする |
| `--json` | — | オフ | いいえ | 結果を JSON で書く |

### elm key certify

```text
elm key certify --root <file> --public <file> --out <file> [options]
```

ルート鍵で署名鍵を証明する鍵証明書を書く。証明は、指定した用途と限られた期間に対してだけ有効だ。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--root` | ファイルのパス | — | はい | 暗号化したルート鍵のファイル |
| `--public` | ファイルのパス | — | はい | 証明する署名鍵の公開鍵のファイル |
| `--use` | `license`、`lease`、`log` | `license` | いいえ | 鍵で署名してよいもの。複数を指定するときは、繰り返すかカンマで区切る |
| `--not-before` | ISO 8601 の日付または時刻 | 現在時刻 | いいえ | 有効期間の始まり |
| `--days` | 整数（1 から 731） | `365` | いいえ | 有効期間の日数 |
| `--out` | ファイルのパス | — | はい | 書き出す証明書のファイル |
| `--passphrase-env` | 変数名 | `ELM_KEY_PASSPHRASE` | いいえ | ルート鍵のパスフレーズを入れた環境変数 |
| `--force` | — | オフ | いいえ | ファイルがすでにあれば上書きする |
| `--json` | — | オフ | いいえ | 結果を JSON で書く |

### elm key thumbprint

```text
elm key thumbprint <public-key-file>
```

ルート鍵や署名鍵などの公開鍵の、鍵 ID（`kid`、JWK のサムプリント）を表示する。次のときに使う。

- `--revoked` に渡す鍵 ID を調べるとき。
- 鍵のファイルを、`elm license inspect` が証明書やライセンスに表示する `kid` と照らし合わせるとき。

インストール鍵には公開鍵のファイルがないので、`--bind-key` に渡すサムプリントはこのコマンドでは得られない。[紐付けに使う値の入手先](#紐付けに使う値の入手先)を参照。

| オプションまたは引数 | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `<public-key-file>` | ファイルのパス | — | はい | 引数。公開鍵の PEM ファイル |

## elm license

### elm license issue

```text
elm license issue --signing-key <file> --certificate <file> --product <id> --license-id <id> --expires <time> --out <file> [options]
```

証明済みの署名鍵で署名したライセンスファイルを発行する。ファイルは書き出す前にトラストストアで検証し、検証に失敗すれば書き出さない。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--signing-key` | ファイルのパス | — | はい | 暗号化した署名鍵のファイル |
| `--certificate` | ファイルのパス | — | はい | 署名鍵の証明書のファイル。複数を指定するときは繰り返す（4 つまで） |
| `--product` | 製品 ID | — | はい | 製品 ID（[製品 ID](#製品-id)を参照） |
| `--license-id` | ライセンス ID | — | はい | ライセンス ID |
| `--kind` | `standard`、`trial`、`server` | `standard` | いいえ | ライセンスの種類 |
| `--feature` | `ID[;ver=RANGE][;seats=N][;exp=DATE]` | — | いいえ | 機能。バージョンの範囲、シート数、有効期限を任意で付けられる（[機能の値](#機能の値)を参照）。複数を指定するときは繰り返す |
| `--expires` | ISO 8601 の日付または時刻、または `never` | — | はい | トークンの有効期限。`never` を指定すると、警告を 1 つか 2 つ書く（表の下の説明を参照） |
| `--grace-days` | 数値（小数も可） | `7`（`trial` では `0`） | いいえ | 猶予期間の日数 |
| `--refresh-days` | 数値（小数も可） | — | いいえ | 有効期限の何日前から、クライアントがオンラインでトークンの更新を始めるか |
| `--bind-key` | サムプリント | — | いいえ | ライセンスを紐付けるインストール鍵の[サムプリント](../explanation/devices-and-proofs.md#インストール鍵)（[紐付けに使う値の入手先](#紐付けに使う値の入手先)を参照） |
| `--fingerprint` | フィンガープリント | — | いいえ | ライセンスを紐付けるマシンフィンガープリント（[紐付けに使う値の入手先](#紐付けに使う値の入手先)を参照）。複数を指定するときは繰り返す |
| `--fingerprint-matching` | `any`、`all`、`ignore` | `any` | いいえ | マシンフィンガープリントをどう照合するか |
| `--lease-minutes` | 数値（小数も可） | `10` | いいえ | サーバーライセンスのみ。リースの期間（分） |
| `--borrow-days` | 数値（小数も可） | `0` | いいえ | サーバーライセンスのみ。借用の上限（日）。`0` なら借用を許さない |
| `--overage` | 整数（0 から 1000） | `0` | いいえ | サーバーライセンスのみ。超過を許すパーセント |
| `--clone` | `deny`、`flag` | `deny` | いいえ | サーバーライセンスのみ。コピーされたアプリのインストールが、コピー元と同じリースを更新したときに `elm-server` がすること（表の下の説明を参照） |
| `--borrow-returns` | 整数（0 から 1000） | `2` | いいえ | サーバーライセンスのみ。1 つのインストールが 30 日間に借用を早期返却できる回数 |
| `--server-borrow-returns` | 整数（1 から 10000） | `10000` | いいえ | サーバーライセンスのみ。サーバーが 30 日間に受け付ける借用の早期返却の回数。すべてのインストールを合わせて数える |
| `--meta` | `key=value` | — | いいえ | ベンダーのメタデータ。複数を指定するときは繰り返す |
| `--out` | ファイルのパス | — | はい | 書き出すライセンスファイル |
| `--trust` | ファイルのパス | `ELM_TRUST_ROOT_KEYS` | いいえ | 書き出す前にライセンスを検証するルート公開鍵のファイル。複数を指定するときは繰り返す |
| `--revoked` | 鍵 ID | — | いいえ | 失効した鍵 ID。複数を指定するときは繰り返す |
| `--passphrase-env` | 変数名 | `ELM_KEY_PASSPHRASE` | いいえ | 署名鍵のパスフレーズを入れた環境変数 |
| `--force` | — | オフ | いいえ | ファイルがすでにあれば上書きする |
| `--json` | — | オフ | いいえ | 結果を JSON で書く |

`--expires never` を指定すると、次の警告を書く。

```text
The license has no expiry. It cannot be revoked once delivered.
```

`--kind server` のときは、2 つ目の警告も書く。

```text
A server license issued by hand is never refreshed, so a cloned server cannot be detected. Without an expiry, a clone works for as long as the original.
```

`--clone` には、次のどちらかを指定する（[再試行とクローン](../explanation/floating-licenses.md#再試行とクローン)）。

- `deny` なら、両方のコピーのリースを止める。
- `flag` なら、クローンを利用ログに記録して、通常どおりリースを更新する。

`--grace-days`、`--refresh-days`、`--lease-minutes`、`--borrow-days` には、`0.5` のような小数も指定できる。ライセンスにはそれぞれを秒単位で、端数を切り捨てて記録する。`--lease-minutes` は 1 秒以上にならなければならない。`--overage`、`--borrow-returns`、`--server-borrow-returns` は整数だけを受け付ける。

ライセンスの種類には、次の規則がある。

- `--lease-minutes`、`--borrow-days`、`--overage`、`--clone`、`--borrow-returns`、`--server-borrow-returns` を、`server` 以外の `--kind` と一緒に指定すると、コマンドは終了コード 2 で止まる。
- `server` のライセンスには、`--bind-key` と、すべての機能の `seats=` も必要だ。
- `standard` と `trial` のライセンスには、`seats=` を付けられない。
- `trial` のライセンスの猶予期間には、`--grace-days 0` しか指定できない。

これらの規則のどれかに反するライセンスは書き出さず、コマンドは終了コード 2 で止まる。

#### 機能の値

値は機能 ID で始め、そのあとに下の部分を、それぞれ `;` に続けて書く。バージョンの範囲にはスペースと `<` や `>` が入るので、シェルでは値全体を引用符で囲む。

| 部分 | 形 | 意味 |
| --- | --- | --- |
| `ID` | テキスト。UTF-8 で 1 から 64 バイトで、`;` を含まない | アプリが求める機能 ID |
| `ver=RANGE` | スペースで区切った 1 から 4 個の比較（下を参照） | ライセンスが対象とする機能のバージョン。たとえば `>=1.0 <2.0`。指定しなければ、すべてのバージョン |
| `seats=N` | 1 以上の整数 | その機能の同時使用シート数。`server` のライセンスでは必須で、それ以外では指定できない |
| `exp=DATE` | ISO 8601 の日付または時刻（`--expires` と同じ） | その機能自体の有効期限。指定しなければ、機能はライセンスと同じだけ有効だ |

`ver=RANGE` の形は次のとおりだ。

- スペースで区切った 1 から 4 個の比較で、すべてを満たさなければならない。
- 比較は、`>=`、`<=`、`>`、`<`、`=` のどれかに、バージョンを続けたもの。
- バージョンは、数字だけからなる `major.minor` または `major.minor.patch`。patch がなければ 0 とみなす。

たとえば、`server` のライセンスで `--feature "pro;ver=>=1.0 <2.0;seats=5;exp=2027-06-30"` と指定すると、`pro` を、1.0 以上 2.0 未満のバージョンに、5 シートで、2027-06-30 00:00 UTC まで許可する。

#### 紐付けに使う値の入手先

`--bind-key` には、インストール鍵（1 台のデバイスやサーバーを識別する鍵ペア）のサムプリントを指定する。`--fingerprint` には、16 進数の小文字 32 文字のマシンフィンガープリントを指定する。どちらも、ライセンスを使うマシンから得る。

- **`elm-server` の場合。** サーバーライセンスがないまま起動すると、`elm-server` は止まり、インストール鍵のサムプリントとフィンガープリントを含むメッセージを表示する。顧客の管理者が、それをベンダーに送る。
- **アプリのデバイスの場合。** `elm` には、これらを表示するコマンドがない。アプリがユーザーに表示しなければならない。これらを得る呼び出しは、[概要](../explanation/overview.md#オフラインのみ)に書いてある。

`elm key thumbprint` はここでは使えない。このコマンドは公開鍵のファイルを読むが、インストール鍵には公開鍵のファイルがないからだ。

### elm license inspect

```text
elm license inspect <license-file> [--json]
```

ライセンスファイルとその証明書のヘッダーとペイロードを表示する。署名は検証しない。

| オプションまたは引数 | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `<license-file>` | ファイルのパス | — | はい | 引数。ライセンスファイル |
| `--json` | — | オフ | いいえ | 結果を JSON で書く |

### elm license verify

```text
elm license verify <license-file> --product <id> [options]
```

ライセンスファイルを、トラストストアと指定した条件で検証する。ライセンスが有効でなければ終了コード 1 を返す。

| オプションまたは引数 | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `<license-file>` | ファイルのパス | — | はい | 引数。ライセンスファイル |
| `--trust` | ファイルのパス | `ELM_TRUST_ROOT_KEYS` | いいえ | 信頼するルート公開鍵のファイル。複数を指定するときは繰り返す |
| `--revoked` | 鍵 ID | — | いいえ | 失効した鍵 ID。複数を指定するときは繰り返す |
| `--product` | 製品 ID | — | はい | ライセンスの対象でなければならない製品 ID |
| `--kind` | `standard`、`trial`、`server` | `standard` | いいえ | ライセンスがとるべき種類 |
| `--feature` | 機能 ID | — | いいえ | ライセンスが許可していなければならない機能 |
| `--version` | `major.minor[.patch]` | — | いいえ | 確かめる機能のバージョン |
| `--key-thumbprint` | サムプリント | — | いいえ | 紐付けたライセンスのための、インストール鍵のサムプリント |
| `--fingerprint` | フィンガープリント | — | いいえ | 現在のマシンフィンガープリント。複数を指定するときは繰り返す。`--key-thumbprint` が必要 |
| `--this-machine` | — | オフ | いいえ | このマシンの、その製品用のフィンガープリントを使う。`--key-thumbprint` が必要 |
| `--json` | — | オフ | いいえ | 結果を JSON で書く |

## elm server

`elm server` のコマンドは、同じマシン上のオンプレミスのライセンスサーバーを管理する。どのコマンドも、指定したデータフォルダーのサーバー 1 つだけを対象にする。`--data` がなければ、データフォルダーは `--product` のマシン全体用のフォルダーになる。

- Windows: `%ProgramData%\ElasticLM\<product>`
- Linux: `/var/lib/elasticlm/<product>`
- macOS: `/Library/Application Support/ElasticLM/<product>`

各リクエストは、送ってから 30 秒以内に、本文を含むレスポンスの全体が届かなければタイムアウトする。

### コマンドを実行するユーザー

`elm server` のコマンドは、`elm-server` を動かしているユーザーで実行する。コマンドは、サーバーのデータフォルダーから管理者トークンを読む。

- Linux と macOS では、このフォルダーを開けるのはサーバーのユーザーと root だけだ。たとえば `sudo -u <server user> <full path of elm> server status --product <id>` のように実行する（フルパスにする理由は [sudo を使うとき](#sudo-を使うとき)にある）。これらの管理のコマンドは root でも実行できる。[サーバーライセンスのコマンド](#サーバーライセンスのコマンド)は、サーバーのユーザー自身で実行する必要がある。[サーバーライセンスのコマンドのフォルダーの確認](#サーバーライセンスのコマンドのフォルダーの確認)を参照。
- Windows では、フォルダーのアクセス制御リストが Administrators グループと SYSTEM にもアクセスを許す。管理者トークンは 1 人のユーザーではなくマシンに対して保護してあるので、これらのアカウントもトークンを読める。

#### サーバーライセンスのコマンドのフォルダーの確認

OS を問わず、[サーバーライセンスのコマンド](#サーバーライセンスのコマンド)は、サーバーのユーザー自身で実行する。これらのコマンドはサーバーのインストール鍵も読む。その前に、サーバーと同じようにデータフォルダーを確かめる（[サーバーが受け付けるフォルダー](server-configuration.md#サーバーが受け付けるフォルダー)）。

- フォルダーの所有者は、コマンドを実行するユーザーか、Linux と macOS では root、Windows では Administrators グループか SYSTEM でなければならない。
- フォルダーとその上のすべてのフォルダーは、そのほかの確認も通らなければならない。

サーバーのユーザー以外で実行すると、次の 2 つの場合に、終了コード 1 で止まる。

- Linux と macOS で、サーバーのユーザーが所有するフォルダーに対して root で実行すると、次の文で始まる行を出す。

  ```text
  error: ELM_INSTALLATION_KEY_UNREADABLE: The folder '<folder>' is not safe for secrets: it is owned by another user.
  ```

- Windows で別の管理者として実行すると、下の文で始まる行を出す。フォルダーのアクセス制御リストが、サーバーのユーザーにアクセスを許していて、それはコマンドを実行しているアカウントではないからだ。

  ```text
  error: ELM_INSTALLATION_KEY_UNREADABLE: The folder '<folder>' is not safe for secrets
  ```

行がデータフォルダーそのものを示すときは、行の終わりは、フォルダーを消すか制限するよう求める。ここではそうせず、サーバーのユーザーでコマンドを実行する。

#### Windows のアカウント

- LocalSystem で動くサーバーは、データフォルダーを作るとき、動いているアカウントである SYSTEM をアクセス制御リストに入れる。そのため、リストにあるのは Administrators グループと SYSTEM だけになる。確認は Administrators グループを通すので、管理者はこのフォルダーでコマンドを実行できる。
- 仮想サービスアカウントや LocalService には、誰もサインインしてコマンドを実行できないので、そのどちらかで動くサーバーには、これらのコマンドを使えない。サーバーを LocalSystem か通常のユーザーアカウントで動かし、後者ならそのアカウントでコマンドを実行する。

### sudo を使うとき

Linux と macOS では `sudo -u <server user>` を使う。`sudo` は、既定では環境変数をコマンドに渡さない（`env_reset` の設定）。

- トラストストアは、`ELM_TRUST_ROOT_KEYS` ではなく `--trust <file>` で渡す。
- `ELM_LICENSE_KEY` もコマンドに届かない。ライセンスキーは、`elm server activate` か `elm server activate-request` に尋ねられたときに打つ。
- `sudo -u <server user> ELM_LICENSE_KEY=<key> …` や `env` で渡さない。キーがコマンドラインに載るからだ。
- sudoers の設定が変数を残すことを許していれば、`sudo --preserve-env=ELM_LICENSE_KEY -u <server user> …` で渡せる（sudo(8)、sudoers(5)）。

`sudo` は、`elm` を、実行した人の `PATH` ではなく、`secure_path` の設定のフォルダーだけで探すこともある（sudoers(5)）。そのため、`sudo -u <server user> <full path of elm> server activate …` のように、`elm` はフルパスで指定する。

サーバーのユーザーが読めるファイルと作業フォルダーを使い、コマンドが書く場所には、サーバーのユーザーが書き込めるようにする。サーバーのユーザーは、`--license` のフォルダーにファイルを作れる必要もある。コマンドは、ライセンスファイルを、隣の一時ファイルを通して書くからだ。このファイルは、データフォルダーか、そのユーザーが書き込める別のフォルダーに置く。

### 管理用のソケットとパスの上限

`elm server` のコマンドは、同じデータフォルダーにあるソケットのファイル `admin.sock` を通して、サーバーの[ローカルの管理 API](administration-api.md#elm-server-のローカルの管理-api) に接続する（Unix ドメインソケット。同じマシンのプログラムどうしが、ポートの代わりに接続に使うファイルだ）。ほかの経路は使わない。TCP の接続は開かず、アドレスも受け取らず、別のマシンのサーバーは管理できない。

- `elm` は、`elm-server` と同じリリースのものを使う。
- Windows では、Windows 10 バージョン 1803 か Windows Server 2019、またはそれ以降が要る。

Unix ドメインソケットのないシステムでは、`elm server` のどのコマンドも、次の行を出して、終了コード 2 で止まる。

```text
error: This system has no Unix domain sockets, which the server's administration API needs. On Windows, Windows 10 version 1803 or Windows Server 2019, or later, is required.
```

`admin.sock` のパスには、UTF-8 で数えた上限がある。データフォルダー自体の絶対パスにも上限がある。

| OS | `admin.sock` のパス | データフォルダーの絶対パス |
| --- | --- | --- |
| Windows と Linux | 107 バイトまで | 96 バイトまで |
| macOS | 103 バイトまで | 92 バイトまで |

ASCII 以外の文字は 1 文字で 2〜4 バイトを使う。相対パスの `--data` は、先に作業フォルダーからの絶対パスに直す（[データフォルダー](server-configuration.md#データフォルダー)）。

パスがこれより長いデータフォルダーに対しては、`elm server` のどのコマンドも、管理者トークンを読む前に、次の行を出して、終了コード 2 で止まる。

```text
error: The path of the administration socket '<path>' is <length> bytes in UTF-8, and this system allows <limit>. Use a data folder with a shorter path.
```

サーバー自身は、そのようなフォルダーでは起動せず、終了コード 1 で終わる。

### トークンが拒否されたとき

コマンドが `ELM_UNAUTHORIZED` を表示したときは、`elm` が読んだ管理者トークンが、実行中のサーバーが持つものではない。読んでからリクエストを送るまでのあいだにサーバーが起動し直したか、`admin.token` が手で置き換えられたか、バックアップから戻されている。次のようにする。

1. コマンドをもう一度実行する。`elm` はトークンを読み直す。
2. 同じコードがまた出るなら、サーバーを再起動する。サーバーは新しいトークンを書く。

### サーバー管理のオプション

`elm server status`、`elm server leases`、`elm server reload`、`elm server seal`、`elm server release` は、実行中のサーバーの管理 API を呼び出す。これらのコマンドは次のオプションをとる。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--product` | 製品 ID | — | `--data` か `--product` | サーバーの製品 ID。既定の場所からデータフォルダーを探すのに使う |
| `--data` | フォルダーのパス | — | `--data` か `--product` | サーバーのデータフォルダー（サーバーの設定 `dataDirectory`） |
| `--json` | — | オフ | いいえ | レスポンスを JSON で書く |

下のどの場合も、この 5 つのコマンドは、標準エラー出力に 1 行を出して止まる。

| 場合 | コマンドが出す行 | 終了コード | すること |
| --- | --- | --- | --- |
| フォルダーに読める管理者トークンがない。指定したフォルダーがサーバーのものではないため | `error: The administrator token cannot be read in '<folder>'. Run elm server as the server's user, on its machine.` | 2 | サーバーの `dataDirectory` が既定のものでなければ、`--data` でそのフォルダーを指定する |
| フォルダーに読める管理者トークンがない。サーバーがサーバーライセンスを持って起動したことがないため（サーバーは、ライセンスの検証が通ってからトークンを作る） | `error: The administrator token cannot be read in '<folder>'. Run elm server as the server's user, on its machine.` | 2 | サーバーを起動する |
| フォルダーに読める管理者トークンがない。コマンドを実行しているユーザーがトークンを読めないため | `error: The administrator token cannot be read in '<folder>'. Run elm server as the server's user, on its machine.` | 2 | サーバーのユーザーでコマンドを実行する |
| フォルダーに `admin.sock` がない。サーバーが実行中ではない | `error: The server cannot be reached: the administration socket '<path>' does not exist.` | 3 | サーバーを起動する。または、サーバーの `dataDirectory` が既定のものでなければ、`--data` でそのフォルダーを指定する |
| 接続に失敗した、または、リクエストから 30 秒以内に、本文を含むレスポンスの全体が届かない。強制終了されたサーバーが残したソケットのファイルは、接続を拒否する | `error: The server cannot be reached: <reason>` | 3 | 理由によって違う。表の下の説明を参照 |
| 成功でもエラーでも、レスポンスの本文が 64 MiB より大きい | `error: ELM_MALFORMED: The server's administration API answered with a body larger than 67108864 bytes.` | 3 | コマンドによって違う。表の下の説明を参照 |
| 成功でもエラーでも、レスポンスの本文が JSON でない。または、`status`、`leases`、`reload` の成功のレスポンスが、JSON だがそのコマンドのレスポンスの形でない | `error: The server answered <status> with a body that is not JSON.` または `error: The server answered <status> with a body that is not the answer asked for.` | 3 | そのフォルダーの `admin.sock` で待ち受けているのは、このリリースの `elm-server` ではない。`--data` か `--product` がサーバーのフォルダーを指していることと、`elm` と `elm-server` が同じリリースのものであることを確かめる。そのあと、サーバーを再起動する |
| サーバーが管理者トークンを拒否した（`401`） | `error: ELM_UNAUTHORIZED: The administrator token is missing or wrong.` | 1 | [トークンが拒否されたとき](#トークンが拒否されたとき)を参照 |
| エラーコードのある、そのほかのエラーのレスポンス | `error: <code>: <reason>` | 1 | [エラーコード](error-codes.md)の、そのコードの行を参照 |
| 本文が JSON か空で、エラーコードのないエラーのレスポンス | `error: The server's administration API answered <status>.` | 1 | そのフォルダーの `admin.sock` で待ち受けているのは、このリリースの `elm-server` ではない。`--data` か `--product` がサーバーのフォルダーを指していることを確かめ、サーバーと同じリリースの `elm` を使う |

行が `error: The server cannot be reached: <reason>` のとき:

- 行の理由が、接続が拒否されたことを示すときは、サーバーを起動する。または、サーバーの `dataDirectory` が既定のものでなければ、`--data` でそのフォルダーを指定する。強制終了されたサーバーが残したソケットのファイルは、消さなくてよい。サーバーの次の起動が消す。
- 理由が `No whole answer came within 30 seconds.` のときは、サーバーは動いているが答えていない。コマンドをもう一度実行し、変わらなければサーバーを再起動する。

本文が 64 MiB より大きいとき:

- サーバーの使われ方で大きくなるのは、`elm server leases` のレスポンスだけだ。リース 1 つは、機能のコードが 3 文字なら 162 バイト、最大で 554 バイトなので、64 MiB には少なくとも 121,135 個のリースが入る。それより多くのリースを持つサーバーでは、リースを一覧できない。
- ほかのコマンドでこの行が出たときは、そのフォルダーの `admin.sock` で待ち受けているのは、このリリースの `elm-server` ではない。`--data` か `--product` がサーバーのフォルダーを指していることを確かめる。

### elm server status

```text
elm server status (--data <folder> | --product <id>) [options]
```

サーバーライセンス、再起動後にリースの再登録をしているかどうか、機能ごとの使用中のシート数を表示する。とるのは[サーバー管理のオプション](#サーバー管理のオプション)だけだ。

### elm server leases

```text
elm server leases (--data <folder> | --product <id>) [options]
```

サーバーが保持しているリースと借用の一覧を表示する。とるのは[サーバー管理のオプション](#サーバー管理のオプション)だけだ。

### elm server reload

```text
elm server reload (--data <folder> | --product <id>) [options]
```

実行中のサーバーに、ライセンスファイルを読み直させる。とるのは[サーバー管理のオプション](#サーバー管理のオプション)だけだ。読み直したファイルが、サーバーがそれまで使っていたものより前のサーバーライセンスだと、新しいほうをすでに受け取ったアプリは、サーバーが新しいほうをまた使うまで、またはアプリがサーバーのピンをリセットするかクライアントを作り直すまで、そのサーバーからの新しいリースを断る（[新しいファイルでは取り上げられないもの](../how-to/renew-a-server-license.md#新しいファイルでは取り上げられないもの)を参照）。

### elm server seal

```text
elm server seal (--data <folder> | --product <id>) [options]
```

サーバーに、利用ログのまだ署名していない行へすぐ署名させる。とるのは[サーバー管理のオプション](#サーバー管理のオプション)だけだ。

### elm server release

```text
elm server release <lease-id> (--data <folder> | --product <id>) [options]
```

リースまたは借用を、サーバー側で解放する。引数のほかに、[サーバー管理のオプション](#サーバー管理のオプション)をとる。

| 引数 | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `<lease-id>` | リース ID | — | はい | `elm server leases` が表示するリース ID |

### サーバーライセンスのコマンド

以下のコマンドは、サーバーのデータフォルダーに保存したアクティベーションを使ってサーバーライセンスを管理する。サーバーを止めていても動く。サーバーのインストール鍵が必要で、この鍵は `elm-server` が初めて起動したときに作る。どのコマンドも下のオプションをとる。各コマンドの節には、そのコマンドだけのオプションと引数を載せる。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--product` | 製品 ID | — | はい | サーバーの製品 ID（サーバーの設定 `product`） |
| `--data` | フォルダーのパス | `--product` のマシン全体用のデータフォルダー | いいえ | サーバーのデータフォルダー（サーバーの設定 `dataDirectory`） |
| `--trust` | ファイルのパス | `ELM_TRUST_ROOT_KEYS` | いいえ | 信頼するルート公開鍵のファイル。複数を指定するときは繰り返す |
| `--revoked` | 鍵 ID | — | いいえ | 失効した鍵 ID。複数を指定するときは繰り返す |

新しいライセンスファイルを書いたとき、サーバーが実行中なら、コマンドはサーバーの[ローカルの管理 API](administration-api.md#elm-server-のローカルの管理-api) にファイルの読み直しを求める。サーバーが止まっていれば、サーバーは起動するときにファイルを読む。`--license` が、フォルダーを指定したサーバーの設定 `license` であれば、そのサーバーは、次に起動するとき、または `elm server reload` のときに、書かれたファイルを読む。

`deactivate`、`deactivate-proof`、`activate-request`、`refresh-request` は、最初に同じ API にサーバーの状態を問い合わせる。コマンドの処理のどこで状態の問い合わせと読み直しのリクエストが入るかを、次の図に示す。

```mermaid
flowchart TD
    Start{"コマンドは deactivate、deactivate-proof、activate-request、refresh-request のどれか？"}
    Start -->|"はい"| Status["サーバーの状態を問い合わせる"]
    Start -->|"いいえ"| Work["コマンドの処理"]
    Status -->|"サーバーは実行中でないとみなした"| Work
    Status -->|"状態が返った。サーバーは動いている"| Which{"どのコマンドか。サーバーはオンラインでライセンスのトークンの更新をしているか？"}
    Which -->|"deactivate か deactivate-proof"| Running["終了コード 1 で止まる"]
    Which -->|"activate-request か refresh-request で、サーバーがオンラインで更新している"| Running
    Which -->|"activate-request か refresh-request で、更新していない"| Work
    Status -->|"ほかのレスポンスや失敗"| Stop["止まり、何も書かない。終了コード 1 か 3"]
    Work --> Written{"新しいライセンスファイルを書いたか？"}
    Written -->|"いいえ"| Done["終わり"]
    Written -->|"はい"| Reload["サーバーにファイルの読み直しを求める"]
    Reload -->|"管理者トークンがない、admin.sock がない、または接続が拒否された"| NotRunning["サーバーは実行中でなく、起動するときにライセンスを読むと表示する。終了コード 0"]
    Reload -->|"サーバーが書いたファイルを読み直した"| Done
    Reload -->|"ほかのレスポンスや失敗"| Failed["ファイルは書かれたまま。エラーの行は 1 つ。終了コード 1 か 3"]
```

#### 読み直しが確かめられないとき

下のどの場合も、ファイルは書かれていて、エラーは標準エラー出力の 1 行で、終了コードは 1 だ。

| 読み直しのリクエストへのレスポンス | コマンドが出す行 | すること |
| --- | --- | --- |
| サーバーが新しいファイルを読んで、それを拒否した（`409`。コードは [`POST /admin/v1/license/reload`](administration-api.md#post-adminv1licensereload) のもの） | `error: the server kept its license: <code>: <reason>` | [エラーコード](error-codes.md)のそのコードの行に従って、コードが示す問題を直す。そのあと `elm server reload` を実行する |
| コードのあるほかのエラー。リクエストそのものが拒否され、サーバーはファイルを読んでおらず、それまでのライセンスを使い続けている | `error: <code>: <reason> The license file is written; the server did not confirm a reload.` | `ELM_UNAUTHORIZED` なら、表の下の手順を参照。ほかのコードなら、[エラーコード](error-codes.md)のそのコードの行を参照 |
| 読み直しのレスポンスではなく、エラーコードもないレスポンス。そのソケットで待ち受ける別のプログラムが返すようなレスポンスだ | `error: The server's administration API answered <status>. The license file is written; the server did not confirm a reload.` | `--data` か `--product` がサーバーのフォルダーを指していることを確かめる。指していれば、サーバーを再起動する。サーバーは、起動するときに、書かれたライセンスファイルを読む |
| サーバーは読み直したが、そのライセンスは書いたものではない | `error: The server reads another license file than --license; pass its setting license.` | サーバーの設定 `license` のパスを `--license` に指定して、コマンドをもう一度実行する |

2 行目の `ELM_UNAUTHORIZED` のときは、次のようにする。

1. `elm server reload` を実行する。このとき `elm` は管理者トークンを読み直す。
2. 同じコードがまた出るなら、`admin.token` は実行中のサーバーのものではない（手で置き換えられたか、バックアップから戻されている）。サーバーを再起動する。サーバーは新しいトークンを書き、ライセンスファイルを読む。

#### 状態の問い合わせや読み直しのリクエストが失敗したとき

状態の問い合わせと、ファイルを書いたあとの読み直しのリクエストは、状態も読み直しのレスポンスも得られないとき、次のどれかになる。

| 場合 | コマンドの動作 | コマンドが出す行 | 終了コード |
| --- | --- | --- | --- |
| 状態の問い合わせで、フォルダーに読める管理者トークンがない、フォルダーに `admin.sock` がない、または `admin.sock` への接続が拒否された（強制終了されたサーバーが残したソケットのファイル） | サーバーは実行中でないとみなし、処理を続ける | なし | コマンドの処理の結果による |
| ファイルを書いたあとの読み直しのリクエストで、同じ 3 つの場合 | サーバーは実行中でないとみなす | 標準出力に `The server is not running; it reads the license when it starts.` | 0 |
| 接続がほかの理由で失敗した、または、レスポンスが最後まで届く前に接続が終わった。どちらも同じ行になる | 止まる | `error: The server's administration API gave no whole answer.` | 3 |
| 何かが接続を受け付けたが、リクエストから 30 秒以内に、本文を含むレスポンスが最後まで返らない | 止まる | `error: The server's administration API did not answer in time.` | 3 |
| 成功でもエラーでも、レスポンスの本文が 64 MiB より大きい | 止まる | `error: ELM_MALFORMED: The server's administration API answered with a body larger than 67108864 bytes.` | 3 |
| 成功のレスポンスの本文が JSON でない | 止まる | `error: The server's administration API answered with a body that is not JSON.` | 3 |
| 状態の問い合わせに、`ELM_UNAUTHORIZED` など、コードのあるエラーが返った | 止まる | `error: <code>: <reason>` | 1 |
| 状態の問い合わせに、状態ではなく、エラーコードもないレスポンスが返った | 止まる | `error: The server's administration API answered <status>.` | 1 |

状態の問い合わせで止まったコマンドは、何も書かない。ファイルを書いたあとは、終了コード 3 のどの行でも、その行に続けて `The license file is written; the server did not confirm a reload.` が出る。読み直しのリクエストへのレスポンスのうち終了コード 1 になるものは、[読み直しが確かめられないとき](#読み直しが確かめられないとき)にある。

この表の、終了コード 3 の行と最後の行の場合は、何かがソケットのファイルで待ち受けているかもしれないので、サーバーが実行中かもしれない。次のようにする。

- `deactivate` と `deactivate-proof` では、サーバーを止めて、コマンドをもう一度実行する。
- ほかのコマンドでは、コマンドをもう一度実行し、同じ行がまた出るなら、サーバーを再起動する。

`ELM_UNAUTHORIZED` については、[トークンが拒否されたとき](#トークンが拒否されたとき)を参照。

### サーバーライセンスのライセンスキー

`elm server activate` と `elm server activate-request` には、サーバーライセンスのライセンスキーが要る。どちらも、キーをコマンドラインでは受け取らない。コマンドラインはシェルの履歴に残り、同じマシンのほかのユーザーがプロセスの一覧で読めるからだ。

- Linux では、既定で、`/proc` がどのプロセスのコマンドラインもすべてのユーザーに見せる（proc(5)）。
- macOS では、`ps -A` がほかのユーザーのプロセスを引数とともに表示する（ps(1)）。

コマンドは、キーを次のように得る。

- キーは、環境変数 `ELM_LICENSE_KEY` から読む。値はそのまま使い、前後の空白も除かない。キーでない値は `ELM_LICENSE_NOT_FOUND` で断られる。
  - `elm server activate` では、`elm-service` がすぐに断る。
  - `elm server activate-request` では、ベンダーがリクエストファイルを処理したときに断られる。
- 変数が設定されていないか空で、入力が対話的なときは、`elm` は標準エラー出力に `License key: ` と書き、キーをターミナルから読む。入力した文字は表示しない。空のキーでは、次の行を書き、終了コード 2 で止まる。

  ```text
  error: The license key must not be empty.
  ```

- 変数が設定されていないか空で、入力がリダイレクトされているときは、次の行を書き、終了コード 2 で止まる。

  ```text
  error: Set the license key in the environment variable ELM_LICENSE_KEY; input is not interactive.
  ```

- キーを読むのは、コマンド自身の確認がすべて通ったあとだ。そのどれかで止まるときは、キーを尋ねない。確認するのは次のものだ。
  - データフォルダー
  - `--service`（`elm server activate`）、または `--out` とサーバーの状態（`elm server activate-request`）
  - サーバーのインストール鍵
  - `--trust` か `ELM_TRUST_ROOT_KEYS` のルート公開鍵と、`--revoked` の鍵 ID
- コマンドが知らない語（引数や `--key` で渡したライセンスキーなど）があると、何も読まず、何も送らずに、終了コード 2 で止まる。出す行は下のとおりで、`<command>` は `activate` か `activate-request` だ。この行は語を繰り返さないので、そこに打ったキーがエラー出力に出ることはない。

  ```text
  error: An argument is not recognized; elm server <command> takes the license key from ELM_LICENSE_KEY, or asks for it.
  ```

これらの確認の順を、次の図に示す。

```mermaid
flowchart TD
    Word{"コマンドが知らない語があるか？"}
    Word -->|"ある"| Unknown["終了コード 2 で止まる: An argument is not recognized"]
    Word -->|"ない"| Checks["コマンド自身の確認: データフォルダー、--service か --out とサーバーの状態、インストール鍵、ルート公開鍵"]
    Checks -->|"確認で止まる"| NoAsk["キーを尋ねずに止まる"]
    Checks -->|"すべて通る"| Env{"ELM_LICENSE_KEY が設定されていて空でないか？"}
    Env -->|"はい"| UseEnv["値をそのまま使う"]
    Env -->|"いいえ"| Tty{"入力は対話的か？"}
    Tty -->|"いいえ、リダイレクトされている"| Redirected["終了コード 2 で止まる: Set the license key in ELM_LICENSE_KEY"]
    Tty -->|"はい"| Prompt["標準エラー出力に License key: と書き、文字を表示せずにキーを読む"]
    Prompt -->|"空"| Empty["終了コード 2 で止まる: The license key must not be empty"]
    Prompt -->|"キーがある"| UseTyped["打ったキーを使う"]
```

自分でキーを打つときは、変数を設定せず、`elm` に尋ねられたときにキーを打つか貼り付ける。こうすると、キーは `elm` のメモリーにだけある。

実行中の `elm` の環境は、OS がそのプロセスのメモリーを読むことを許すプログラム（Linux では、同じユーザーと root のもの）から読める。また、シェルで設定した変数は、そのシェルからあとで起動するどのプログラムにも渡る。

変数は、スクリプトと CI のためのものだ。CI では、CI サービスのシークレットから変数を設定し、スクリプトに書いた値からは設定しない。

キーを表示せず、履歴にも残さずに手で変数を設定するには、使っているシェルの下の行を打ち、キーを貼り付ける。使い終えたら消す。

| シェル | 変数を設定する | 表示されるもの | 消す |
| --- | --- | --- | --- |
| PowerShell 7.1 以降 | `$env:ELM_LICENSE_KEY = Read-Host -MaskInput` | 1 文字ごとにアスタリスク | `Remove-Item Env:ELM_LICENSE_KEY` |
| Bash か zsh | `read -rs ELM_LICENSE_KEY; export ELM_LICENSE_KEY` | 何も表示しない | `unset ELM_LICENSE_KEY` |

`ELM_LICENSE_KEY=<key> elm …` や `env ELM_LICENSE_KEY=<key> elm …` とは書かない。キーがまたコマンドラインに載るからだ。

### elm server activate

```text
elm server activate --product <id> --service <url> --license <file> [options]
```

`elm-service` を使ってサーバーのライセンスをオンラインでアクティベーションし、ライセンスファイルを書く。ライセンスキーは `ELM_LICENSE_KEY` から読むか、尋ねる（[サーバーライセンスのライセンスキー](#サーバーライセンスのライセンスキー)）。[サーバーライセンスのコマンドのオプション](#サーバーライセンスのコマンド)もとる。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--service` | `https` の URL、またはループバックアドレスの `http` の URL | — | はい | `elm-service` の URL |
| `--license` | ファイルのパス | — | はい | サーバーのライセンスファイル（サーバーの設定 `license`） |

### elm server refresh

```text
elm server refresh --product <id> --service <url> --license <file> [options]
```

`elm-service` を使って、サーバーのライセンスのトークンの更新をオンラインで行い、ライセンスファイルを書く。[サーバーライセンスのコマンドのオプション](#サーバーライセンスのコマンド)もとる。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--service` | `https` の URL、またはループバックアドレスの `http` の URL | — | はい | `elm-service` の URL |
| `--license` | ファイルのパス | — | はい | サーバーのライセンスファイル（サーバーの設定 `license`） |

### elm server deactivate

```text
elm server deactivate --product <id> --service <url> [options]
```

サーバーのライセンスのアクティベーション解除をオンラインで行い、ライセンスファイルを削除する。サーバーが実行中なら、終了コード 1 で止まる。[サーバーライセンスのコマンドのオプション](#サーバーライセンスのコマンド)もとる。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--service` | `https` の URL、またはループバックアドレスの `http` の URL | — | はい | `elm-service` の URL |
| `--license` | ファイルのパス | — | いいえ | サーバーのライセンスファイル。このアクティベーションのファイルであるときだけ削除する |

### elm server activate-request

```text
elm server activate-request --product <id> --out <file> [options]
```

`elm offline process` に渡す、オフラインのアクティベーションのリクエストファイル（`.elmreq`）を書く。実行中のサーバーがオンラインでライセンスのトークンの更新をしているあいだは、終了コード 1 で止まる。これは、設定 [`service.url`](server-configuration.md#service) があり、データフォルダーにアクティベーションがあるサーバーが動いているあいだのことだ。ライセンスキーは `ELM_LICENSE_KEY` から読むか、尋ねる（[サーバーライセンスのライセンスキー](#サーバーライセンスのライセンスキー)）。[サーバーライセンスのコマンドのオプション](#サーバーライセンスのコマンド)もとる。

リクエストファイルはライセンスキーを含む。

- Linux と macOS では、`elm` はこのファイルをモード `0600` で書き、所有者だけが読める。
- Windows では、秘密鍵のファイルと同じく、ファイルは置いたフォルダーのアクセス権を引き継ぐ（[パスフレーズ](#パスフレーズ)）。そのため、ほかの人が読めないフォルダーに置く。
- `--force` のときは、前のファイルに書き込まずに、新しいファイルで置き換える。
- ほかの人が読める場所にコピーしない。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--out` | ファイルのパス | — | はい | リクエストファイルの書き出し先 |
| `--renew` | — | オフ | いいえ | 待機中のリクエストの期限が切れる前に、新しいリクエストを作る。それまでのリクエストファイルは置き換わるので、捨てなければならない |
| `--force` | — | オフ | いいえ | ファイルがすでにあれば上書きする |

### elm server refresh-request

```text
elm server refresh-request --product <id> --out <file> [options]
```

`elm offline process` に渡す、オフラインのトークンの更新のリクエストファイル（`.elmreq`）を書く。実行中のサーバーがオンラインでライセンスのトークンの更新をしているあいだは、[`elm server activate-request`](#elm-server-activate-request) に書いたとおり、終了コード 1 で止まる。[サーバーライセンスのコマンドのオプション](#サーバーライセンスのコマンド)もとる。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--out` | ファイルのパス | — | はい | リクエストファイルの書き出し先 |
| `--renew` | — | オフ | いいえ | 待機中のリクエストの期限が切れる前に、新しいリクエストを作る。それまでのリクエストファイルは置き換わるので、捨てなければならない |
| `--force` | — | オフ | いいえ | ファイルがすでにあれば上書きする |

### elm server import

```text
elm server import <answer> --product <id> --license <file> [options]
```

待機中のリクエストに対するサービスのレスポンスファイル（`.elmresp`）を取り込み、ライセンスファイルを書く。[サーバーライセンスのコマンドのオプション](#サーバーライセンスのコマンド)もとる。

| オプションまたは引数 | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `<answer>` | ファイルのパス | — | はい | 引数。サービスのレスポンスファイル（`.elmresp`） |
| `--license` | ファイルのパス | — | はい | サーバーのライセンスファイル（サーバーの設定 `license`） |

### elm server deactivate-proof

```text
elm server deactivate-proof --out <file> --product <id> [options]
```

オフラインのアクティベーション解除のプルーフ（`.elmdeact`）を書き、アクティベーションとそのライセンスファイルを削除する。サーバーが実行中なら、終了コード 1 で止まる。[サーバーライセンスのコマンドのオプション](#サーバーライセンスのコマンド)もとる。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--out` | ファイルのパス | — | はい | アクティベーション解除のプルーフ（`.elmdeact`）の書き出し先 |
| `--force` | — | オフ | いいえ | ファイルがすでにあれば上書きする |
| `--license` | ファイルのパス | — | いいえ | サーバーのライセンスファイル。このアクティベーションのファイルであるときだけ削除する |

### elm server forget-proof

```text
elm server forget-proof --product <id> [options]
```

保存しているアクティベーション解除のプルーフを、サービスが受け取ったあとで破棄し、サーバーがもう一度アクティベーションできるようにする。とるのは[サーバーライセンスのコマンドのオプション](#サーバーライセンスのコマンド)だけだ。

## elm admin

`elm admin` のコマンドは、`elm-service` にサインインし、その管理 API を呼び出す。

- サービスの URL は `https`、またはループバックアドレスの `http` だ。
- 保存したログインは、そのログインを作った URL と同じオリジン（スキーム、ホスト、ポート）へのリクエストにだけ使う。
- アクセストークンは、期限切れまで 60 秒を切ると更新する。
- トークンと鍵を標準出力や標準エラー出力に書くことはない。

ID プロバイダーと `GET /v1/admin/oidc` のレスポンスは、それぞれ、リクエストから 30 秒のうちに本文を含む全体が届き、256 KiB 以下でなければならない。そうでないときは、`elm admin login` と、`elm admin request` と `elm offline process` が行う保存したログインの更新で、次のどちらかの行を出し、終了コード 3 で止まる。

```text
error: <URL> cannot be reached: No whole answer came within 30 seconds.
error: ELM_MALFORMED: The answer of <URL> is larger than 262144 bytes.
```

`elm admin login` がサインインの承認を待つあいだは、トークンのリクエストのこうした失敗を、ネットワークの失敗として扱う。リクエストの間隔を 2 倍にして（60 秒まで）また尋ね、デバイスコードの期限が切れるまで続ける。期限が切れると、次の行を出し、終了コード 1 で止まる。

```text
error: The device code expired before the sign-in was approved.
```

`elm admin logout` でのこうした失敗については、[elm admin logout](#elm-admin-logout) を参照。

### elm admin login

```text
elm admin login --url <url>
```

`elm-service` の ID プロバイダーで（OIDC のデバイス認可フローを使って）サインインし、ログインを保存する。それまでのログインは置き換える。サインイン用のアドレスとコードは標準エラー出力に書く。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--url` | `https` の URL、またはループバックアドレスの `http` の URL | — | はい | `elm-service` の URL |

### elm admin logout

```text
elm admin logout
```

保存したログインを削除する。ID プロバイダーが対応していれば、その前にリフレッシュトークンを失効させる。アクセストークンは、期限が切れるまで有効なままだ。

このコマンドにはオプションがない。

- 保存したログインがなければ、標準出力に `Not signed in.` を書き、終了コード 0 で終わる。
- ID プロバイダーが失効に `200` 以外の状態を返したときは、標準エラー出力に次の行を書き、そのあとは失効したときと同じように進む。

  ```text
  The identity provider answered <status> to the revocation; the login is removed all the same.
  ```

失効のリクエストが、[elm admin](#elm-admin) に挙げたどれかの形で失敗したとき、`elm admin logout` は次のように動く。

1. `The refresh token was not revoked: ` のあとに、[elm admin](#elm-admin) に挙げた、その失敗の行を続けた 1 行を、`error:` を付けずに標準エラー出力に書く。
2. それでもログインを消す。
3. 標準出力に `Signed out.` を書く。
4. 終了コード 0 で終わる。

### elm admin request

```text
elm admin request <METHOD> <path> [--body <file>] [--url <url>]
```

管理 API を 1 回呼び出す。

- 成功したレスポンスの本文は標準出力に書く。本文が改行で終わらなければ、最後に改行を書く。空の本文では何も書かない。
- それ以外のレスポンスでは、終了コード 1 で終わる。標準エラー出力に次の行を書き、そのあとにレスポンスの本文の先頭 64 KiB を書く。

  ```text
  error: the service answered <status>.
  ```

| オプションまたは引数 | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `<METHOD>` | `GET`、`POST`、`PUT`、`PATCH`、`DELETE` | — | はい | 引数。HTTP メソッド |
| `<path>` | `/v1/admin/` で始まるパス | — | はい | 引数。パス。クエリを含めてもよい。2,048 文字以内で、フラグメント、バックスラッシュ、`.` や `..` のセグメント、`%2e`、`%2f`、`%5c` を含まないこと |
| `--body` | ファイルのパス | — | いいえ | `application/json` として送る JSON ファイル。64 KiB まで。それより大きいファイルでは、何も送らずに終了コード 2 で止まる |
| `--url` | `https` の URL、またはループバックアドレスの `http` の URL | `ELM_SERVICE_URL`、次に保存したログインの URL | いいえ | `elm-service` の URL |

- `ELM_API_KEY` が設定されていればそれを使い、なければ保存したログインを使う。どちらもなければ、終了コード 2 で止まる。
- リダイレクトはたどらない。
- レスポンスのヘッダーが 100 秒のうちに届かなければタイムアウトする。
- タイムアウトしたときと、リクエストがサービスに届かないときは、終了コード 3 で止まる。出す行は `error: The service cannot be reached:` で始まる。
- 本文には全体の時間の上限がないので、大きなファイルも最後まで読める。

本文のバイトが 100 秒のあいだ 1 つも届かなければ、それまでに届いた分を書いたあとで、次の行を出し、終了コード 3 で止まる。

```text
error: The service cannot be reached: No byte of the answer came within 100 seconds.
```

## elm offline

### elm offline process

```text
elm offline process --url <url> --in <file> [--out <file>] [options]
```

オフラインのアクティベーションのリクエスト、トークンの更新のリクエスト、またはアクティベーション解除のプルーフを `elm-service` に送る。リクエストの場合は、デバイスが取り込むレスポンスファイルを書く。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--url` | `https` の URL、またはループバックアドレスの `http` の URL | — | はい | `elm-service` の URL |
| `--in` | ファイルのパス | — | はい | リクエストファイル（`.elmreq`）またはアクティベーション解除のプルーフ（`.elmdeact`） |
| `--out` | ファイルのパス | — | リクエストでは必須。アクティベーション解除のプルーフでは指定できない | アクティベーションまたはトークンの更新のリクエストに対するレスポンス（`.elmresp`）の書き出し先 |
| `--force` | — | オフ | いいえ | レスポンスファイルがすでにあれば上書きする |
| `--json` | — | オフ | いいえ | 結果を JSON で書く |

ファイルの送り先は次のとおりだ。

- `ELM_API_KEY` があるか、`--url` と同じオリジンへの `elm admin login` を保存してあれば、サービスの管理用の窓口に送る。
- そうでなければ、公開の窓口に送る。

サービスがファイルを断ったときは、終了コード 1 で終わり、レスポンスのエラーコードとメッセージを書く。レスポンスが problem 形式でなければ、コードは `?` になり、メッセージは空になる。

```text
error: <code>: <message>
```

リダイレクトはたどらない。下の場合は、コマンドは終了コード 3 で打ち切り、レスポンスファイルは書かない。

| 場合 | コマンドが出す行 |
| --- | --- |
| サービスに届かない | `error: The service cannot be reached: <reason>` |
| リクエストから 30 秒以内に、本文を含むレスポンスの全体が届かない | `error: The service cannot be reached: No whole answer came within 30 seconds.` |
| HTTP の状態にかかわらず、レスポンスの本文が 256 KiB より大きい | `error: ELM_MALFORMED: The service's answer is larger than 262144 bytes.` |
| リクエストへの成功のレスポンスに、発行したライセンスがない | `error: The service's answer is not an issued license.` |

## elm secret

### elm secret create

```text
elm secret create --out <file> [options]
```

`elm-service` のシークレットのファイルを書く。中身は 32 バイトの乱数を base64 で書いた 1 行だ。1 つのファイルは、次のどちらかとして使う。

- ノンスのシークレット。サービスの設定 [`nonce.secretFile`](service-configuration.md#nonce) で指定する。
- 管理画面のサインインの鍵暗号化鍵。[`dataProtection.kekFile`](service-configuration.md#dataprotection) で指定する。

用途ごとに別のファイルを作ること。長さは、どちらの用途でも 32 バイトに固定している。ノンスのシークレットにサービスが求める最小の長さで、鍵暗号化鍵の長さでもあるからだ。

`secret file: <file>` を表示する。`--json` を付けると、`file` にファイルのパスを入れたオブジェクトを書く。シークレットそのものは、標準出力にも標準エラー出力にも書かない。

- Linux と macOS では、ファイルをモード `0600` で書く。
- Windows では、ファイルは置いたフォルダーのアクセス権を引き継ぐ。
- `--force` のときは、秘密鍵と同じく、新しいファイルで前のファイルを置き換える。

| オプション | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `--out` | ファイルのパス | — | はい | 書き出すシークレットのファイル |
| `--force` | — | オフ | いいえ | ファイルがすでにあれば上書きする |
| `--json` | — | オフ | いいえ | 結果を JSON で書く |

## elm log

### elm log verify

```text
elm log verify <files>... [options]
```

ライセンスサーバーの利用ログや借用の記録、または `elm-service` の利用ログについて、署名とチェーンを検証する。エラーが見つかれば終了コード 1 を、警告だけなら 0 を返す。

| オプションまたは引数 | 値 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `<files>` | ファイルまたはフォルダーのパス | — | はい（1 つ以上） | 引数。ログのファイル、またはログのファイルを入れたフォルダー。ファイル名の順に、古いものから検証する |
| `--product` | 製品 ID | — | サーバーのログでは必須 | サーバーライセンスの製品 ID。`elm-service` のログでは使わない |
| `--node` | ノード名。`A`–`Z`、`a`–`z`、`0`–`9`、`-` からなる 1 から 64 文字 | — | `elm-service` の利用ログのフォルダーでは必須 | ファイル（`usage-<node>-*.jsonl`）を検証するノード。`--stream usage` で、フォルダーを指定したときだけ使える |
| `--stream` | `usage`、`borrows` | `usage` | いいえ | 検証するログ。利用ログか借用の記録か |
| `--trust` | ファイルのパス | `ELM_TRUST_ROOT_KEYS` | いいえ | 信頼するルート公開鍵のファイル。複数を指定するときは繰り返す |
| `--revoked` | 鍵 ID | — | いいえ | 失効した鍵 ID。複数を指定するときは繰り返す |
| `--license` | サーバーライセンスの ID | — | いいえ | 各ファイルに署名していなければならないサーバーライセンス（表の下を参照） |
| `--json` | — | オフ | いいえ | 結果を JSON で書く |

`--license` を指定すると、次のファイルはエラーになる。

- ほかのサーバーライセンスが 1 行でも署名したファイル。
- `elm-service` のファイル。

出力には、ファイルごとに、署名した鍵のサーバーライセンスのすべてか、`elm-service` が出る。形は[利用ログの検証](logs.md#利用ログの検証)にある。

## 例

ファイル名、ID、鍵は架空のものだ。

```text
elm key root create --out root.key.pem
elm key signing create --out signing.key.pem
elm key certify --root root.key.pem --public signing.key.pem.pub.pem --use license --days 365 --out signing.cert
elm license issue --signing-key signing.key.pem --certificate signing.cert --trust root.key.pem.pub.pem \
  --product example-editor --license-id LIC-0001 --feature "pro;ver=>=1.0 <2.0" --expires 2027-12-31 --out LIC-0001.elmlic
elm license verify LIC-0001.elmlic --trust root.key.pem.pub.pem --product example-editor --feature pro --version 1.4
elm server status --product example-editor
elm admin request GET /v1/admin/licenses --url https://licensing.example.com
elm offline process --url https://licensing.example.com --in server.elmreq --out server.elmresp
elm secret create --out nonce.secret
elm log verify ./usage --product example-editor --trust root.key.pem.pub.pem
```
