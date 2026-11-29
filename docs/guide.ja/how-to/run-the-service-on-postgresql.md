---
sidebar_position: 20
---

# サービスを PostgreSQL で動かす

このガイドは、`elm-service` を PostgreSQL で動かすベンダーの運用担当者に向けている。PostgreSQL は、サービスの複数のノードが共有できるデータベースだ。SQLite は 1 つのノードにしか使えない。

このガイドでは、次のことをする。

- サービス用のデータベースとロールを用意する。
- [SaaS 型のアクティベーションサービスを動かして .NET のアプリをオンラインでアクティベーションする](../tutorials/activate-an-app-online.md)の設定を PostgreSQL に移す。
- `pg_dump` でデータベースをバックアップし、`pg_restore` で復元する。
- 複数のノードが何を共有し、どの順で新しいバージョンに移るかを示す。

試すために、このガイドでは Docker のある Linux ホストのコンテナで PostgreSQL を起動する。ほかの環境では、次のようにする。

- Windows や macOS では、Linux の仮想マシンか、Docker を入れた WSL の Linux ディストリビューションで進める。
- 自分の PostgreSQL サーバーがあるなら、コンテナは使わず、同じ SQL をそのサーバーで実行する。

<!-- steps:after page=docs/guide/tutorials/activate-an-app-online.md -->

## 始める前に

- コマンドは、チュートリアルのフォルダーで、その `tools` フォルダーを `PATH` に足した状態で打つ。
- チュートリアルを Windows や macOS で進めたときは、`tools` にチュートリアルの Linux 用のアーカイブ（`-linux-x64.tar.gz` か `-linux-arm64.tar.gz`）が要る。同じリリースからダウンロードして確かめ、チュートリアルがアーカイブを扱ったのと同じように、Linux ホストで `tools` に展開する。
- 仮想マシンや WSL で進めるときは、チュートリアルのフォルダーを、その鍵やファイルと一緒にそこへコピーし、[サービスを起動する](../tutorials/activate-an-app-online.md#サービスを起動する)のとおりに、そこのターミナルで `ELM_SIGNING_PASSPHRASE` を設定する。
- サービスは、[サービスを起動する](../tutorials/activate-an-app-online.md#サービスを起動する)のとおりに 2 つ目のターミナルで動かし、そのターミナルで `ELM_SIGNING_PASSPHRASE` を設定しておく。
- `elm-service` は PostgreSQL 15 から 18 で動く。

サービスは、チュートリアルのデータを SQLite から移さない。PostgreSQL では空のデータベースで起動するので、製品、ポリシー、ライセンスはそこで作り直す。

## 試すための PostgreSQL サーバーを起動する

1. ポート 5432 が空いていることを確かめる。ポートが空いていれば、`ss -ltn 'sport = :5432'` は見出しの行だけを表示する。
   - 自分の PostgreSQL がすでにポート 5432 で待ち受けているなら、`-p 127.0.0.1:5433:5432` のようにホスト側の別のポートを使い、下の接続文字列にもそのポートを書く。
2. ホストのループバックアドレスでだけ待ち受けるように、コンテナで PostgreSQL 18 を起動する。パスワードは試すためだけのものだ。使い続けるサーバーには、このような値を決して使わない。

<!-- steps:run -->
```shell
docker run -d --name elm-postgres -p 127.0.0.1:5432:5432 -e POSTGRES_PASSWORD=try-only-postgres postgres:18@sha256:edb0c08dc33befd0262ab3b5cf1c4f3f8cfd8b09e88c05b45adee29d6761ddb6
docker exec elm-postgres sh -c 'until pg_isready -q -h 127.0.0.1 -U postgres; do sleep 1; done'
```

2 行目は、サーバーが TCP で接続を受け付けるようになるまで待つ。コンテナは最初に、TCP では待ち受けないサーバーでデータを準備するからだ。

## ロールとデータベースを作る

サービスは自分専用のロールで接続する。このロールはサービスのデータベースを所有し、それ以外は何も所有しない。

1. SQL をファイルに書く。`try-only-elm` の代わりに、自分で決めたパスワードを使う。下の接続文字列にも、同じパスワードを使う。

<!-- steps:file path=create-elm.sql -->
```sql
CREATE ROLE elm LOGIN PASSWORD 'try-only-elm';
CREATE DATABASE elm OWNER elm;
CREATE DATABASE elm_restored OWNER elm;
```

2 つ目のデータベース `elm_restored` は、下で復元を試すためのものだ。

2. このファイルを、コンテナの中で `psql` で実行する。

<!-- steps:run -->
```shell
docker cp create-elm.sql elm-postgres:/tmp/
docker exec elm-postgres psql -U postgres -v ON_ERROR_STOP=1 -f /tmp/create-elm.sql
```

自分のサーバーでは、管理者のロールで次のコマンドを実行する。

```shell
psql -h <host> -U <admin-role> -v ON_ERROR_STOP=1 -f create-elm.sql
```

データベースのテーブルは、サービスが `setup` を実行するときか起動するときに、自分で作る。

## サービスの接続先を PostgreSQL にする

1. `database.connection` の中身を、PostgreSQL の接続文字列に置き換える。

<!-- steps:file path=database.connection -->
```text
Host=127.0.0.1;Port=5432;Database=elm;Username=elm;Password=try-only-elm
```

2. このファイルにはロールのパスワードが入る。Linux と macOS では、所有者だけが読めるようにする。

   ```shell
   chmod 600 database.connection
   ```

3. `service.json` で、`database.provider` を `postgres` に変える。

<!-- steps:file path=service.json -->
```json
{
  "database": {
    "provider": "postgres",
    "connectionFile": "database.connection"
  },
  "signing": {
    "key": "signing.key.pem",
    "certificates": ["signing.cert"]
  },
  "trust": {
    "rootKeys": ["root.pub.pem"]
  },
  "nonce": {
    "secretFile": "nonce.secret"
  },
  "bootstrapOwner": {
    "iss": "https://idp.example",
    "sub": "tutorial"
  }
}
```

### ネットワーク越しに接続するサーバー

接続文字列は、[elm-service の設定](../reference/service-configuration.md#database)にあるとおり Npgsql の形式だ。試すためのサーバーはホストのループバックアドレスで待ち受けるので、接続に TLS は要らない。

ネットワーク越しに接続するサーバーでは、下の例のように次のものを設定する。

- `SSL Mode=VerifyFull`。
- `Root Certificate` に、サーバーの証明書に署名した CA の PEM ファイル。

```text
Host=db.example.com;Port=5432;Database=elm;Username=elm;Password=example-password;SSL Mode=VerifyFull;Root Certificate=/etc/elm-service/db-ca.pem
```

次のときに、`setup` とサービスは終了コード 2 で止まる。

- ほかのマシンのサーバーで、`SSL Mode` が `VerifyFull`、`VerifyCA`、`Disable` のどれでもない。
- ループバックアドレスも含めてどのサーバーでも、`Root Certificate`、`SSL Certificate`、`SSL Key` のどれかが存在しないファイルを指す。

モードごとに何を確かめるかと、`Root Certificate` がないときに Npgsql が CA をどこで探すかは、[ネットワーク越しの PostgreSQL](../reference/service-configuration.md#ネットワーク越しの-postgresql)にある。

### サービスを準備して起動する

1. チュートリアルと同じように、新しいデータベースを準備し、最初の API キーを作る。

<!-- steps:run capture=pg-api-key env=ELM_API_KEY -->
```shell
elm-service setup --config service.json
```

`setup` は `elm` にテーブルを作り、1 行目に新しい API キーを表示する。

2. [最初の API キー](../tutorials/activate-an-app-online.md#最初の-api-キー)のとおりに、キーを `ELM_API_KEY` に読み込む。チュートリアルのキーは SQLite のデータベースにあるので、ここでは使えない。
3. 2 つ目のターミナルで Ctrl+C を押し、そこでサービスをもう一度起動する。そのターミナルには `ELM_SIGNING_PASSPHRASE` がまだ設定されている。

<!-- steps:background ready=http://127.0.0.1:8080/health -->
```shell
elm-service --config service.json
```

`service.started` の行には、今度は `database Postgres` と出る。

4. 1 つ目のターミナルで、製品をもう一度作る。

<!-- steps:run capture=pg-product-id pattern="([0-9a-f]{8}-[0-9a-f-]{27})" -->
```shell
elm admin request POST /v1/admin/products --body product.json --url http://127.0.0.1:8080
```

その `id` が、下の `<pg-product-id>` だ。

## pg_dump でバックアップする

`elm-service backup` がコピーできるのは SQLite のデータベースだけだ。PostgreSQL では、PostgreSQL の `pg_dump` を使う。これは、サービスが動いているあいだでも整合性の取れたコピーを取る。

- サーバーと同じメジャーバージョンか、それより新しい `pg_dump` を使う。ここでは、サーバーのコンテナにあるものを使う。
- `pg_restore` が読めるカスタム形式（`-Fc`）で書き出す。

コピーを書き出し、コンテナの外にコピーする。

<!-- steps:run -->
```shell
docker exec elm-postgres pg_dump -U elm -d elm -Fc -f /tmp/elm.dump
docker cp elm-postgres:/tmp/elm.dump elm.dump
```

自分のサーバーでは、PostgreSQL のクライアントツールがあるマシンで次のコマンドを実行する。

```shell
pg_dump -h <host> -U elm -d elm -Fc -f elm.dump
```

- [サービスをバックアップして復元する](back-up-and-restore-the-service.md#データベースをバックアップする)が SQLite のファイルについて書いているとおり、コピーは自分だけが読める場所に置く。SQLite のファイルと同じデータが入っているからだ。
- そのガイドに挙げているとおり、データベースの外にあるファイルも取っておく。

## pg_restore で復元する

1. コピーを 2 つ目のデータベースに復元する。`--no-owner` を付けると、復元するロール `elm` が、作ったものの所有者になる。

<!-- steps:run -->
```shell
docker exec elm-postgres pg_restore -U elm -d elm_restored --no-owner /tmp/elm.dump
```

2. 確かめるには、サービスの接続先を `elm_restored` にする。

<!-- steps:file path=database.connection -->
```text
Host=127.0.0.1;Port=5432;Database=elm_restored;Username=elm;Password=try-only-elm
```

3. 2 つ目のターミナルで Ctrl+C を押し、そこでサービスをもう一度起動する。

<!-- steps:background ready=http://127.0.0.1:8080/health -->
```shell
elm-service --config service.json
```

4. 製品を読む。

<!-- steps:run capture=pg-product-code pattern="(acme-cad)" -->
```shell
elm admin request GET /v1/admin/products/<pg-product-id> --url http://127.0.0.1:8080
```

`elm` は製品 `acme-cad` を表示する。

試し終えたら、次のどちらかにする。

- `database.connection` を `Database=elm` に戻し、サービスを再起動する。
- `Data Source=service.db` と `"provider": "sqlite"` で、チュートリアルの SQLite に戻す。

### 本番で復元する

[復元で取り消されるもの](back-up-and-restore-the-service.md#復元で取り消されるもの)に挙げているとおり、復元するとバックアップの後のことはすべて取り消される。

1. [バックアップを復元する](back-up-and-restore-the-service.md#バックアップを復元する)のとおりに、先に監査ログを保存しておく。
2. すべてのノードを止める。
3. 次のどちらかの方法で、空のデータベースに復元する。
   - データベースを削除して作り直す。
   - 新しいデータベースを作り、すべてのノードの接続文字列を変える。
4. ノードをもう一度起動する。

## 複数のノードを動かす

サービスのすべてのノードは同じデータベースに接続し、次のものを同じにしておく。

- ノンスのシークレット（`nonce.secretFile`）。あるノードが出したノンスを、別のノードでも受け付けられるようにするためだ。
- 署名鍵とその鍵証明書、そのパスフレーズ。
- ルート公開鍵と、失効させた鍵 ID（`trust`）。
- 管理画面のサインインを有効にしているときは、管理画面のサインインに使う鍵暗号化鍵（`dataProtection.kekFile`）。

ノードごとに違うものと、ノードのまとめ方は次のとおりだ。

- 各ノードには別々の `node.name` を付け、それぞれが自分の利用ログのファイルを書くようにする。
- ノードは 1 つのロードバランサーの後ろに置き、そのアドレスをすべてのノードの `publicUrls` に入れる。
- [リクエストのレートを制限する](limit-request-rates.md#複数のノードと再起動)にあるとおり、レート制限はノードごとに設定する。

ノードと、ノードが共有するものを図に示す。

```mermaid
flowchart LR
    C["アプリ、elm、管理画面"] --> LB["ロードバランサー（そのアドレスを publicUrls に入れる）"]
    LB --> N1["elm-service のノード（ノードごとに別の node.name）"]
    LB --> N2["elm-service のノード（ノードごとに別の node.name）"]
    N1 --> DB[("PostgreSQL のデータベース")]
    N2 --> DB
    SAME["どのノードでも同じ: ノンスのシークレット、署名鍵とその鍵証明書とパスフレーズ、trust、管理画面のサインインを使うなら dataProtection.kekFile"] -.- N1
    SAME -.- N2
```

## 複数のノードをアップグレードする

新しいバージョンは、起動するときにデータベースのマイグレーションを適用する。そのとき PostgreSQL のロックを使うので、1 つのノードがマイグレーションするあいだ、ほかのノードは待つ。

マイグレーションのあと、古いバージョンのノードはそのデータベースでは起動しない。終了コード 1 で終わり、次の行を表示する。

```text
The database has schema version <n>, which this elm-service does not know; it is older than the database.
```

そのため、次の順で進める。

1. 上と同じように、`pg_dump` でデータベースをバックアップする。
2. すべてのノードを止める。
3. 新しいバージョンでノードを 1 つ起動し、`service.started` が出るまで待つ。そのノードがマイグレーションを適用し、ログの `Schema versions applied` に適用したものを挙げる。
4. ほかのノードを新しいバージョンで起動する。

新しいバージョンの最初のノードが起動する前に、古いバージョンのノードをすべて止めておく。そうすれば、マイグレーションのあいだに古いバージョンのノードがデータベースで処理をすることはない。

古いバージョンに戻すには、[サービスをアップグレードする](upgrade-the-service.md#古いバージョンに戻す)にあるとおり、手順 1 のバックアップを空のデータベースに復元し、古いバージョンを起動する。

## PostgreSQL のコンテナを止めて削除する

このガイドのコンテナは試すためだけのものだ。

1. サービスを止める。
2. コンテナを止める: `docker stop elm-postgres`。
3. コンテナを、そのデータボリュームと一緒に削除する: `docker rm -v elm-postgres`。データボリュームには、データベースとロールのパスワードのハッシュが入っている。
4. チュートリアルのフォルダーの `elm.dump` と `create-elm.sql` も削除する。

## 関連するページ

- `elm-service` の設定の [`database`](../reference/service-configuration.md#database) と [`node`](../reference/service-configuration.md#node)。
- [サービスをバックアップして復元する](back-up-and-restore-the-service.md): バックアップに何が入り、復元で何が取り消されるか。
- [サービスをコンテナで動かす](run-the-service-in-a-container.md): 設定をボリュームに入れて、イメージで動かす方法。
