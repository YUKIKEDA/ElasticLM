---
sidebar_position: 18
---

# サービスをアップグレードする

このガイドは、`elm-service` を 1 つのノードと SQLite で動かしていて、それを新しいバージョンに移すベンダーの運用担当者に向けている。

- 新しいバージョンにはデータベースのマイグレーションが加わっていることがあり、サービスは起動時にそれを適用する。
- マイグレーションを元に戻す手段はない。新しいバージョンがデータベースにマイグレーションを適用すると、古いバージョンはそのデータベースを拒否する。

そのため、このガイドでは、まずバックアップを取り、それからサービスを止め、実行ファイルを置き換えて、もう一度起動する。

このガイドは、[SaaS 型のアクティベーションサービスを動かして .NET のアプリをオンラインでアクティベーションする](../tutorials/activate-an-app-online.md)の設定で、`elm-service` が `http://127.0.0.1:8080` で動いている状態から始める。

手順の順序と、元に戻し方を図に示す。

```mermaid
flowchart TD
    B["elm-service backup: before-upgrade.db"] --> S["サービスを止める"]
    S --> X["新しいアーカイブを tools に展開する"]
    X --> T["elm-service を起動する: 新しいマイグレーションを適用する"]
    T --> Q["サービスがこれまでのデータを返すか確かめる: elm admin request GET /v1/admin/products/…"]
    Q --> C{"新しいバージョンを使い続けるか"}
    C -- "続ける" --> K["新しいバージョンのままでよいとわかるまで before-upgrade.db を取っておく"]
    C -- "戻す" --> M{"新しいバージョンがマイグレーションを適用したか"}
    M -- "していない" --> G["サービスを止め、古い実行ファイルを戻して起動する"]
    M -- "した" --> R["監査ログを保存し、サービスを止め、古い実行ファイルを戻し、before-upgrade.db を復元して起動する"]
```

<!-- steps:after page=docs/guide/tutorials/activate-an-app-online.md -->

## 始める前に

コマンドは、チュートリアルのフォルダーで、その `tools` フォルダーを `PATH` に足した状態で打つ。

サービスや API キーがないときは、次のようにする。

- **サービスが止まっている:** [サービスを起動する](../tutorials/activate-an-app-online.md#サービスを起動する)のとおりに、2 つ目のターミナルでもう一度起動する。
- **`ELM_API_KEY` が設定されていない**（ターミナルを閉じたときなど）:
  1. `elm-service setup --config service.json` で新しい API キーを作る。
  2. [最初の API キー](../tutorials/activate-an-app-online.md#最初の-api-キー)のとおりに、`ELM_API_KEY` に読み込む。

  `elm-service setup` は、サービスが動いているときも含め、実行するたびに新しいキーを作る。前に作ったキーも有効なままだ。

### 今動かしているバージョンを書き留める

`elm-service` には `--version` オプションがない。バージョンは、`elm-service-<version>-<RID>.zip` のような、展開したアーカイブの名前にある。

1. 今動かしているバージョンを書き留める。
2. 新しいバージョンをしばらく動かすまで、そのアーカイブを取っておく。

### 新しいバージョンを手に入れる

1. 新しいバージョンのアーカイブ `elm-service-<version>-<RID>` を [Releases のページ](https://github.com/YUKIKEDA/ElasticLM/releases)からダウンロードする。
2. チュートリアルと同じように、`SECURITY.md` の [Checking a download](https://github.com/YUKIKEDA/ElasticLM/blob/main/SECURITY.md#checking-a-download) のとおりに確かめる。
3. 設定の変更がないか、リリースノートを読む。

このガイドで置き換えるのは `elm-service` だけだ。同じリリースの `elm` ツールは別のアーカイブ `elm-<version>-<RID>` に入っていて、同じ方法で置き換える。

## データベースをバックアップする

`elm-service backup` はファイルを上書きしない。前のアップグレードの `before-upgrade.db` が残っていたら、それを作ったバージョンを名前に入れるなどして、先に名前を変えておく。そうしないと、`backup` は終了コード 1 と `The backup file 'before-upgrade.db' exists.` で終わる。

サービスがまだ古いバージョンで動いているうちに、データベースをコピーする。

<!-- steps:run capture=schema-version pattern="schema version ([0-9]+)" -->
```shell
elm-service backup --config service.json --out before-upgrade.db
```

`elm-service backup` は、次のように、バックアップのファイルとそのスキーマのバージョンを表示する。

```text
backup: before-upgrade.db, schema version 13
```

新しいバージョンのままでよいと確かめられるまで、このファイルを取っておく。古いバージョンに戻す手段はこれしかない。

どこに置くか、ほかに何を取っておくかは、[サービスをバックアップして復元する](back-up-and-restore-the-service.md)で説明している。

## 実行ファイルを置き換えてサービスを起動する

1. 2 つ目のターミナルで Ctrl+C を押して、サービスを止める。
2. チュートリアルと同じように、新しいアーカイブを、古いファイルを上書きして `tools` フォルダーに展開する。
   - Windows:

     ```powershell
     Expand-Archive elm-service-<version>-<RID>.zip -DestinationPath tools -Force
     ```

   - Linux と macOS:

     ```shell
     tar -xzf elm-service-<version>-<RID>.tar.gz -C tools
     ```

3. `ELM_SIGNING_PASSPHRASE` がまだ設定されている 2 つ目のターミナルで、サービスをもう一度起動する。

<!-- steps:background ready=http://127.0.0.1:8080/health -->
```shell
elm-service --config service.json
```

ログには次のように出る。

- **新しいバージョンにマイグレーションがある:** サービスは起動時にそれを適用し、どれを適用したかをログに出す。この行は、Web ホストのエントリー（アドレス、`Application started`、`Content root path`）のあとに出る。

  ```text
  info: elm-service[3]
        Schema versions applied: 14
  ```

- **新しいマイグレーションがない:** ログにこの行は出ない。
- **どちらの場合も:** ログは `service.started` の行で終わる。

リリースノートに別の指示がない限り、設定ファイルはそのままでよい。

### サービスを確かめる

チュートリアルの製品を読むなどして、サービスがこれまでのデータを返すことを確かめる。`<product-id>` は製品の `id` で、`elm admin request GET /v1/admin/products --url http://127.0.0.1:8080` で製品の `code` と一緒に一覧できる。

<!-- steps:run capture=product-code pattern="(acme-cad)" -->
```shell
elm admin request GET /v1/admin/products/<product-id> --url http://127.0.0.1:8080
```

`elm` は製品 `acme-cad` を表示する。

### 複数のノードで動かすとき

SQLite で動かせるのは 1 つのノードだけだ。PostgreSQL で複数のノードを動かすときは、次のようにする。

- データベースは、PostgreSQL の `pg_dump` でバックアップする。`elm-service backup` がコピーできるのは SQLite だけで、PostgreSQL では終了コード 2 と `Use pg_dump to back up a PostgreSQL database.` で終わる。
- サービスをまた使い始める前に、すべてのノードを新しいバージョンに移す。新しいバージョンがマイグレーションしたデータベースでは、古いバージョンのノードは起動しない。

## 古いバージョンに戻す

マイグレーションを元に戻す手段はない。新しいバージョンが、古いバージョンの知らないマイグレーションをデータベースに適用すると、古いバージョンはそのデータベースでは起動しない。終了コード 1 で終わり、次のような行を表示する。

```text
The database has schema version 14, which this elm-service does not know; it is older than the database.
```

マイグレーションのないアップグレードなら、データベースは古いバージョンが知っている形のままだ。古いバージョンは、これまでどおりそのデータベースで起動する。

古いバージョンの実行ファイルを戻すには、取っておいた古いバージョンのアーカイブを、[実行ファイルを置き換えてサービスを起動する](#実行ファイルを置き換えてサービスを起動する)の手順 2 と同じように、新しいバージョンのファイルを上書きして `tools` に展開する。

マイグレーションのないアップグレードから戻すには、次のようにする。

1. サービスを止める。
2. 古いバージョンの実行ファイルを `tools` に戻す。
3. 起動する。

マイグレーションのあとで戻すには、[バックアップを復元する](back-up-and-restore-the-service.md#バックアップを復元する)の手順を、`backup.db` を `before-upgrade.db` に読み替えて進める。

1. 新しいバージョンがまだ動いているうちに、復元の手順 1 のとおりに、その監査ログを保存する。
2. サービスを止める。
3. 古いバージョンの実行ファイルを `tools` に戻す。
4. 復元の手順 3 と 4 のとおりに、`before-upgrade.db` を `service.db` の代わりに置く。
5. 復元の手順 5 から 7 のとおりに、古いバージョンを起動して確かめ、保存した監査ログにある操作をもう一度する。

古い実行ファイルは、起動の前に戻しておく。復元の手順で起動するのは `tools` にある `elm-service` なので、それがまだ新しいバージョンなら、復元したファイルにまたマイグレーションを適用してしまう。

そうすると、バックアップを取ったあとのことはすべてなくなる。何がなくなるかは[復元で取り消されるもの](back-up-and-restore-the-service.md#復元で取り消されるもの)に挙げている。

## 関連するページ

- [サービスをバックアップして復元する](back-up-and-restore-the-service.md): バックアップに何が入るかと、その復元のしかた。
- [elm-service の設定](../reference/service-configuration.md#コマンドラインと終了コード): サービスの終了コード。
- [ログ](../reference/logs.md): サービスのログのエントリー。適用したスキーマのバージョンも含む。
