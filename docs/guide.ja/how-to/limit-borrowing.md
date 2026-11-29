---
sidebar_position: 11
---

# 借用を制限する

このガイドは、`elm-server` を動かしていて、借用をサーバーライセンスが認めるより短くしたい、または通常のリースのためにシートを空けておきたい顧客の管理者に向けている。

借用は、期限が切れるまでアプリがネットワークの外に持ち出すリースだ。詳しくは[借用](../explanation/floating-licenses.md#借用)で説明している。

このガイドは、[ライセンスサーバーを動かして .NET のアプリでフローティングライセンスのリースを受ける](../tutorials/use-a-floating-license.md)を終えた状態から始める。次のものがある。

- 借用を認めるサーバーライセンスを持つ `elm-server`
- そのチュートリアルのアプリ

<!-- steps:after page=docs/guide/tutorials/use-a-floating-license.md -->

## 始める前に

コマンドは、チュートリアルのフォルダーで、その `tools` フォルダーを `PATH` に足した状態で打つ。

下の手順では、次のものを使う。

- サーバーの設定ファイル `server.json`
- そのデータフォルダー `server-data`
- ルート公開鍵 `root.pub.pem`
- `app` にあるチュートリアルのアプリと、そのデータフォルダー `client-data`

サーバーが止まっていたら、[サーバーを起動する](../tutorials/use-a-floating-license.md#サーバーを起動する)のとおりに、2 つ目のターミナルでもう一度起動する。

アプリは借用の前に通常のリースを受けるので、2 つのシートのうち 1 つが空いていなければならない。

- **この 1 時間のうちにアプリを 2 回動かしたとき:** 両方のシートが借用されていて、アプリは `ELM_NO_SEATS` を表示する。次のどちらかをする。
  - 借用の期限が切れるまで待つ。期限は借用してから 1 時間後だ。
  - [最初からやり直す](../tutorials/use-a-floating-license.md#最初からやり直す)のとおりに、チュートリアルをやり直す。

例では、チュートリアルの値を使う。

- 製品 `acme-cad`
- シート 2 つの機能 `pro`
- 最長 1 日の借用を認めるサーバーライセンス

自分の値に置き換える。

## 上限を知る

借用を制限するのは、次の 2 者だ。

| 上限 | 決める人 | 場所 |
| --- | --- | --- |
| 借用の最長期間 | ベンダー | サーバーライセンス。`elm license issue` の `--borrow-days` で、既定の `0` では借用ができない。 |
| 1 つのインストールが借用を早期返却できる回数 | ベンダー | サーバーライセンス。`--borrow-returns` で、既定は 30 日に 2 回。 |
| サーバーがすべてのインストールから受け付ける早期返却の回数 | ベンダー | サーバーライセンス。`--server-borrow-returns` で、既定は 30 日に 10,000 回。 |
| より短い借用の最長期間 | 自分 | サーバーの設定の `borrow.maxDuration`。サーバーは、これとサーバーライセンスの上限のうち短いほうを使う。 |
| 通常のリースのために残すシート | 自分 | サーバーの設定の `borrow.reserve` で、既定は 0。借用したあとに空いているシートがこれより少なくなる借用は拒否される。 |

サーバーが `--server-borrow-returns` の上限に達すると、次のようになる。

- 数えている早期返却のうち十分な数が 30 日より古くなるまで、サーバーはどの早期返却も `ELM_RETURN_NOT_ALLOWED` で拒否する。
- 借用は期限まで残る（[早期返却](../explanation/floating-licenses.md#早期返却)）。

借用の制限は、ベンダーが認めるより厳しくはできるが、緩くはできない。

- サーバーライセンスの上限より長い `borrow.maxDuration` は効かない。
- サーバーが貸し出したとしても、サーバーライセンスが認めるより長い借用のリースは、アプリの `LicenseClient` が `ELM_LEASE_OUT_OF_BOUNDS` で拒否する。

ベンダーの上限を変えるには、[サーバーライセンスを更新する](renew-a-server-license.md)のとおりに、ベンダーが新しいサーバーライセンスを発行する。

## 借用の最長期間を設定する

`server.json` に `borrow` を足し、`maxDuration` を `d.hh:mm:ss` の形で指定する。たとえば次のようになる。

| 値 | 期間 |
| --- | --- |
| `00:30:00` | 30 分 |
| `7.00:00:00` | 7 日 |

ほかの設定はそのままにする。チュートリアルの設定なら、ファイルは次のようになる。

<!-- steps:file path=server.json -->
```json
{
  "product": "acme-cad",
  "listen": "https://127.0.0.1:7070",
  "license": "server.elmlic",
  "dataDirectory": "server-data",
  "trust": {
    "rootKeys": ["root.pub.pem"]
  },
  "borrow": {
    "maxDuration": "00:30:00"
  }
}
```

サーバーは設定を起動時にしか読まないので、再起動する。

1. 2 つ目のターミナルで Ctrl+C を押して、サーバーを止める。
2. もう一度起動する。

<!-- steps:background ready=https://127.0.0.1:7070/v1/server/license -->
```shell
elm-server --config server.json
```

サーバーが前に貸し出した借用は、そのまま残る。上限が効くのは新しい借用だ。

期間でない値や、範囲（1 秒から 100 年）を外れた値を指定すると、サーバーは止まる。そのとき、サーバーは次のようにする。

- 終了コード 2 で終わる
- `error:` で始まる行を表示する

## 上限より長い借用が拒否されることを確かめる

チュートリアルのアプリをもう一度動かす。アプリは 1 時間の借用を求める。これは新しい上限より長い。

<!-- steps:run exit=1 -->
```shell
dotnet run --project app -- root.pub.pem client-data
```

アプリは次のように動く。

1. サーバーは起動したばかりなので、チュートリアルと同じように、アプリはまず待つ。
   - 待つ前に、`waiting 48 s: the server is reclaiming leases after its start` のような行を表示する。
   - 待つのは、サーバーの起動から 1 分のうちの残りの時間なので、長くても 1 分ほどだ。
   - その 1 分がもう過ぎていれば、待たず、この行も表示しない。
2. 通常のリースを受けて返却する。
3. 借用は拒否される。

アプリは終了コード 1 で終わり、次のように表示する。

<!-- steps:expect -->
```text
leased: pro
ELM_BORROW_NOT_ALLOWED: The borrow period is longer than allowed.
```

30 分以下の借用を求めるアプリなら、借用できる。サーバーが何を保持しているかを尋ねる。

<!-- steps:run -->
```shell
elm server status --data server-data
```

<!-- steps:expect -->
```text
  pro: 1 of 2 seats in use (2 with overage, 1 borrowed)
```

1 つの借用はチュートリアルのもので、サーバーが再起動をまたいで保持していた。拒否された借用はシートを使っていない。

この行になるのは、チュートリアルで借用してから 1 時間以内だ。1 時間を過ぎると、チュートリアルの借用は期限が切れていて、行は次のようになる。

```text
  pro: 0 of 2 seats in use (2 with overage, 0 borrowed)
```

## 通常のリースのためにシートを残す

この節は設定の例を示すだけで、このガイドの手順ではこの設定をしない。試すには、`server.json` の `borrow` をこれに置き換えて、[借用の最長期間を設定する](#借用の最長期間を設定する)のとおりにサーバーを再起動する。

シートが借用されないように残しておくには、`borrow` に `reserve` を設定する。たとえば、各機能でシートを 1 つ残すなら次のようにする。

```json
  "borrow": {
    "maxDuration": "00:30:00",
    "reserve": 1
  }
```

再起動すると、借用したあとに空いているシートが `reserve` より少なくなる借用は、次のエラーで拒否される。

```text
ELM_NO_SEATS: No seats are free to borrow for the feature.
```

- ここでのようにシートが 2 つあって 1 つが借用されているなら、新しい借用はすべて拒否される。空いているシートは通常のリースのために残る。
- `reserve` は、機能ごとに別々にシートを数える。

サーバーは先に借用の期間を確かめ、そのあと `reserve` で残すシートを確かめる。図はこの 2 つの確認だけを示す。サーバーはほかの確認もする。

```mermaid
flowchart TD
    B["借用のリクエスト"] --> L{"borrow.maxDuration とサーバーライセンスの上限のうち、短いほうより長いか"}
    L -- "長い" --> NA["拒否: ELM_BORROW_NOT_ALLOWED"]
    L -- "長くない" --> R{"借用すると、その機能の空いているシートが borrow.reserve より少なくなるか"}
    R -- "少なくなる" --> NS["拒否: ELM_NO_SEATS"]
    R -- "少なくならない" --> OK["サーバーは借用の処理を続ける"]
```

そのため、1 時間を求めるチュートリアルのアプリは、上の `maxDuration` があると、やはり `ELM_BORROW_NOT_ALLOWED` を受け取る。`ELM_NO_SEATS` を見るには、`maxDuration` を指定せずに `reserve` を設定する。

上限をなくすには、`server.json` から `borrow` を外し、サーバーを再起動する。

## 関連するページ

- [借用](../explanation/floating-licenses.md#借用): 上限、早期返却、再起動をまたぐ借用。
- `elm-server` の設定の [`borrow`](../reference/server-configuration.md#borrow)。
- [`ELM_BORROW_NOT_ALLOWED` と `ELM_NO_SEATS`](../reference/error-codes.md) とほかのエラーコード。
