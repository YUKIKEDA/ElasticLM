---
sidebar_position: 10
---

# サーバーライセンスを更新する

このガイドは、`elm` でサーバーライセンスを手作業で発行するベンダーと、新しいファイルを `elm-server` に入れる顧客の管理者に向けている。サーバーライセンスの期限が切れる前や、シートや機能が変わるときに使う。

サーバーは動いたまま新しいファイルを読むので、アプリはリースを保持したままでいられる。

このガイドは、[ライセンスサーバーを動かして .NET のアプリでフローティングライセンスのリースを受ける](../tutorials/use-a-floating-license.md)を終えた状態から始める。`elm license issue` で作ったサーバーライセンスを持つ `elm-server` がある状態だ。サーバーライセンスを `elm-service` から受け取ったサーバーは、更新の方法が違う。[elm-service でアクティベーションしたサーバー](#elm-service-でアクティベーションしたサーバー)を参照。

<!-- steps:after page=docs/guide/tutorials/use-a-floating-license.md -->

## 始める前に

コマンドは、チュートリアルのフォルダーで、その `tools` フォルダーを `PATH` に足した状態で打つ。

下の手順では、チュートリアルの次のファイルとフォルダーを使う。

- 署名鍵 `signing.key.pem` とその鍵証明書 `signing.cert`
- ルート公開鍵 `root.pub.pem`
- サーバーのデータフォルダー `server-data`

チュートリアルでは 1 台のマシンが両方の役を務める。実際の運用では、ベンダーが自分のマシンでファイルを発行し、管理者に送る。

サーバーが止まっていたら、[サーバーを起動する](../tutorials/use-a-floating-license.md#サーバーを起動する)のとおりに、2 つ目のターミナルでもう一度起動する。

例では、チュートリアルの値を使う。自分の値に置き換える。

- 製品 `acme-cad`
- ライセンス ID `floating-server`
- シート 2 つの機能 `pro`

下の手順を誰がするかを図に示す。

```mermaid
sequenceDiagram
    participant A as 管理者（elm server）
    participant R as elm-server
    participant V as ベンダー（elm license issue）
    A->>R: elm server status
    R-->>A: license、expires、key（インストール鍵のサムプリント）
    A->>V: サムプリント
    V->>V: --bind-key とほかのオプションを前と同じにして elm license issue
    V->>A: 新しい server.elmlic
    A->>A: 古いファイルのコピーを取っておき、新しいファイルを license のパスに置く
    A->>R: elm server reload
    alt 新しいファイルが確認を通る
        R-->>A: reloaded: 新しいファイルのライセンスとトークン ID
    else 通らない
        R-->>A: error: コードと理由。古いライセンスを使い続ける
        A->>A: 古いファイルを戻す
    end
```

## 今のサーバーライセンスを見る

サーバーが何を保持しているかを尋ねる。

<!-- steps:run -->
```shell
elm server status --data server-data
```

`elm` は、サーバーライセンスとそのシートを表示する。

```text
product: acme-cad
license: floating-server (token FAKEjti000000000000002)
expires: 2099-12-31 00:00:00Z
key: FAKE-SERVER-KEY-00000000000000000000000000K
serving
leases: 1
  pro: 1 of 2 seats in use (2 with overage, 1 borrowed)
```

<!-- steps:expect -->
```text
expires: 2099-12-31 00:00:00Z
```

- `license` は、使用中のファイルのライセンス ID とトークン ID だ。
- `expires` は、その期限だ。
- `key` はサーバーのインストール鍵の[サムプリント](../explanation/devices-and-proofs.md#インストール鍵)で、新しいファイルはこの鍵に紐付けなければならない。

## 新しいファイルを発行する

ベンダーとして、`elm license issue` でサーバーライセンスをもう一度発行する。

- 変えるのは、更新の目的のもの（ここでは期限）だけにする。
- ほかのオプションは、すべて前と同じに指定する。同じ `--license-id`、`--bind-key`、`--feature`、`--lease-minutes`、`--borrow-days` だ。

省いたオプションは既定の値に戻る。たとえば次のようになる。

- リースの期間は 10 分に戻る。
- 借用はなしに戻る。
- 猶予期間は 7 日に戻る。

`--license-id` を新しくすると、アプリが知らないライセンスになる。アプリはそれぞれ、最初に確かめたサーバーライセンスの ID を保持しているので、そのサーバーを `ELM_SERVER_PIN_MISMATCH` で拒否する。

すべてのオプションとその既定の値は [`elm license issue`](../reference/elm-cli.md#elm-license-issue) に挙げている。

ここではベンダーのマシンがサーバーのマシンでもある。そのため、コマンドはサーバーの `license` のファイルに直接書き込み、`--force` で古いファイルを上書きする。

1. サーバーが新しいファイルを拒否したときに戻せるように、先に古いファイルのコピーを取っておく。
   - PowerShell では、次のように打つ。

     ```powershell
     Copy-Item server.elmlic server.elmlic.old
     ```

   - Bash や zsh では、次のように打つ。

     ```shell
     cp server.elmlic server.elmlic.old
     ```

2. `<server-key>` は、上の `key:` のあとのサムプリントに置き換える。43 文字すべてを正確に写す。そのあと発行する。

<!-- steps:run -->
```shell
elm license issue --signing-key signing.key.pem --certificate signing.cert --product acme-cad --license-id floating-server --kind server --feature "pro;seats=2" --expires 2100-12-31T00:00:00Z --bind-key <server-key> --lease-minutes 1 --borrow-days 1 --trust root.pub.pem --out server.elmlic --force
```

`elm` は署名鍵のパスフレーズを尋ね、次のように表示する。

```text
Passphrase for 'signing.key.pem':
license file: server.elmlic
license ID: floating-server
token ID: FAKEjti000000000000003
```

発行するときは、署名鍵の鍵証明書が有効でなければならない。新しいファイルにはその鍵証明書が入るからだ。

実際の運用では、次のようにする。

- ベンダーとして、新しいファイルを顧客の管理者に送る。
- 管理者として、古いファイルのコピーを取っておき、新しいファイルをサーバーの設定の `license` のパスに置く。

## サーバーに読み込ませる

動いているサーバーに、ライセンスファイルを読み直させる。

<!-- steps:run -->
```shell
elm server reload --data server-data
```

`elm` は、新しいファイルのライセンス ID とトークン ID を表示する。

```text
reloaded: license floating-server, token FAKEjti000000000000003
```

このトークン ID を、`elm license issue` が表示したものと比べる。両者は同じだ。

`elm server reload` が新しいトークン ID とともに `reloaded:` を表示したら、記録として要るのでなければ `server.elmlic.old` を削除する。サーバーに古いファイルを二度と渡してはならない。

- PowerShell では、次のように打つ。

  ```powershell
  Remove-Item server.elmlic.old
  ```

- Bash や zsh では、次のように打つ。

  ```shell
  rm server.elmlic.old
  ```

サーバーは、起動するときと同じように新しいファイルを確かめる。

- 製品
- 自分のインストール鍵
- マシンフィンガープリント
- トラストストア

期限を確かめる。

<!-- steps:run -->
```shell
elm server status --data server-data
```

<!-- steps:expect -->
```text
expires: 2100-12-31 00:00:00Z
```

サーバーが貸し出したリースと借用は、そのまま残る。

### 新しいファイルが確認に通らないとき

- サーバーは古いライセンスを使い続ける。
- `elm` は `error:`、エラーコード、理由を表示し、終了コード 1 で終わる。

たとえば、別のインストール鍵に紐付いたファイルでは次のようになる。

```text
error: ELM_WRONG_INSTALLATION: The server license does not verify: The license is bound to another installation key. This server's installation key is FAKE-SERVER-KEY-00000000000000000000000000K.
```

メッセージの最後にあるサムプリントは、`elm server status` が `key` として表示する値と同じものだ。これをベンダーに送ると、ベンダーはこの値を `--bind-key` に指定してファイルを発行し直す。

確認に通るファイルが手に入るまで、`license` のパスに古いファイルを戻しておく。ここでは `server.elmlic.old` から戻す。戻さないと、サーバーは次に起動するときに新しいファイルを読み直し、検証に通らないので起動しない。

すべてのコードは[エラーコード](../reference/error-codes.md)に挙げている。

## シートや機能を変える

更新では、ライセンスが与えるものも変えられる。`--feature` に新しいシートや機能を指定する。

新しいライセンスのシートが減ったり、機能がなくなったりしても、サーバーは貸し出したリースを取り上げない。代わりに、そのリースの更新を拒否する。

| 変更 | サーバーがリースの更新をどう扱うか |
| --- | --- |
| シートが減った | ある機能で保持されているシートが新しい数より多いあいだは、その機能のリースの更新をすべて `ELM_NO_SEATS` で拒否する（注 1）。 |
| 機能がなくなった | その機能のリースの更新を `ELM_FEATURE_NOT_LICENSED` で拒否するので、そのリースはリースの期間 1 回分のうちに終わる。 |

注 1: 拒否は、十分な数のリースの期限が切れるまで続く。借用も保持されているものとして数えるので、借用の期限が切れるまで続くことがある。

借用は期限が切れるまで有効なままだ。こうした変更の前に貸し出した借用の早期返却は、`ELM_RETURN_NOT_ALLOWED` で拒否する。どの変更がこれに当たるかは[早期返却](../explanation/floating-licenses.md#早期返却)で説明している。

## 新しいファイルでは取り上げられないもの

手作業で読み込ませたファイルを、サーバーは置き換える前のファイルと比べない。`elm license issue` で発行したファイルには、比べるためのシーケンス番号がないからだ。

そのため、シートを減らす更新のあとでも、次のことが起きる。

- 管理者は古いファイルをもう一度読み込ませることができ、サーバーはその期限が切れるまでそれを使う。
- 新しいほうのサーバーライセンスをすでに受け取ったアプリは、そのあと、そのサーバーからの新しいリースと更新をすべて `ELM_LEASE_OUT_OF_BOUNDS` で断る。レスポンスが古いほうのサーバーライセンスを名指すからだ。これは、サーバーが新しいほうをまた使うまで続く。

サーバーが古いファイルを使っているあいだにリースを受けるには、アプリは次のどちらかをする。

- `ResetServerPin`（C では `elm_client_reset_server_pin`）を呼ぶ。
- `LicenseClient` を作り直す。

`ExpectedServerLicenseId` を設定していなければ、クライアントはそのあと、最初の接続と同じように、次に受け取ったサーバーライセンスを信頼する。

手作業で発行したライセンスファイルは失効させられない。

### サーバーが与えるものを減らせるようにするには

ベンダーとして、サーバーが与えるものを減らせるようにしておく必要があるなら、次のどちらかをする。

- 期限を短くしてファイルを発行する。期限を短くすれば、更新のたびに内容を変える機会がある。
- サーバーを `elm-service` でアクティベーションして、オンラインで更新させる（`service.url`）。
  - オンラインで更新するこのサーバーは、シーケンス番号を使って更新する。同じライセンスの古いファイルを手作業で読み込ませても、1 時間以内に最新のライセンスに戻る。

オフラインでアクティベーションしたサーバーは、管理者が次の更新を取り込むまで、手作業で読み込ませたファイルを使い続ける。

このことは、顧客のサーバーでのほかの限界と一緒に、[セキュリティモデル](../explanation/security-model.md#顧客のライセンスサーバー上)に挙げている。

## elm-service でアクティベーションしたサーバー

`elm server activate` で `elm-service` からサーバーライセンスを受け取ったサーバーは、データフォルダーにアクティベーションを保存していて、それを使ってライセンスを更新する。

- オンライン。`service.url` にベンダーの `elm-service` を指定しているときは、ライセンスの期限が切れる前にサーバーが自分で更新する。`elm server refresh` を使えば、すぐに更新する。
- オフライン。`elm server refresh-request` でリクエストファイルを書き、ベンダーがそれを `elm-service` で処理し、`elm server import` でそのレスポンスを取り込む。

このようなサーバーに、手作業で発行したファイルを読み込ませない。

- アクティベーションを更新すると、読み込ませたファイルはそのアクティベーションのライセンスで上書きされる。
- `service.url` を指定しているときは、読み込ませたファイルが同じライセンスの古いものなら、サーバーは 1 時間以内にアクティベーションのライセンスに戻る。

詳しくは次のページを読む。

- [elm-service でサーバーライセンスをアクティベーションする](activate-a-server-license-with-elm-service.md)で、どちらの方法も手順を追って示している。
- [サーバーライセンスのコマンド](../reference/elm-cli.md#サーバーライセンスのコマンド)に、コマンドを挙げている。
- [`service`](../reference/server-configuration.md#service) で、設定を説明している。

## 関連するページ

- [`elm-server` の運用](../explanation/floating-licenses.md#elm-server-の運用): サーバーがベンダーから受け取るものと、更新の方法。
- 次のコマンドのすべてのオプション:
  - [`elm license issue`](../reference/elm-cli.md#elm-license-issue)
  - [`elm server reload`](../reference/elm-cli.md#elm-server-reload)
  - [`elm server status`](../reference/elm-cli.md#elm-server-status)
- [借用を制限する](limit-borrowing.md): サーバーライセンスとサーバーでの借用の上限。
