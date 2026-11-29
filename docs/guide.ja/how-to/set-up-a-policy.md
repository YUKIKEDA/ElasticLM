---
sidebar_position: 1
---

# ポリシーを設定する

このガイドは、`elm-service` を運用するベンダーが、販売するライセンスの規則を決めるためのものだ。決めるのは次のことだ。

- 1 つのライセンスを何台のデバイスで使えるか。
- アプリがライセンスファイルを更新できないときに、どれだけ動き続けるか。
- ライセンスをデバイスに紐付けるか、それともフローティングのシートを貸し出すか。

これらの規則はポリシーが持ち、その下で作るライセンスはすべてその規則に従う。製品、ポリシー、ライセンスについては[アクティベーション](../explanation/activation.md)で説明している。

このガイドは、次の状態から始める。

- `elm-service` が `http://127.0.0.1:8080` で動いている。
- ターミナルの環境変数 `ELM_API_KEY` に、サービスの API キーが 1 つ入っている。
- サービスに、機能を持つ製品がある。

[SaaS 型のアクティベーションサービスを動かして .NET のアプリをオンラインでアクティベーションする](../tutorials/activate-an-app-online.md)で、これをすべて準備できる。

<!-- steps:after page=docs/guide/tutorials/activate-an-app-online.md -->

## 始める前に

コマンドは、チュートリアルのフォルダーで、その `tools` フォルダーを `PATH` に足した状態で打つ。

先に 2 つのことを確かめる。

- サービスが止まっていたら、[サービスを起動する](../tutorials/activate-an-app-online.md#サービスを起動する)のとおりに、2 つ目のターミナルでもう一度起動する。
- ターミナルを閉じたなどの理由で `ELM_API_KEY` が設定されていなければ、次のようにする。
  1. `elm-service setup --config service.json` で新しい API キーを作る。
  2. [最初の API キー](../tutorials/activate-an-app-online.md#最初の-api-キー)のとおりに、それを `ELM_API_KEY` に読み込む。

  `elm-service setup` は、サービスが動いているときも含め、実行するたびに新しいキーを作る。前に作ったキーも有効なままだ。

例では、チュートリアルの値を使う。製品 `acme-cad`、その機能 `pro`、`http://127.0.0.1:8080` のサービスだ。自分の値に置き換える。

下のファイルの `<product-id>` は製品の `id` だ。次のコマンドで、製品の `code` と一緒に一覧できる。

<!-- steps:run -->
```shell
elm admin request GET /v1/admin/products --url http://127.0.0.1:8080
```

下の出力にある ID、ライセンスキー、日時は架空の値だ。手元のマシンでは毎回違う値になる。

## 設定を選ぶ

どの設定にも既定の値があるので、ポリシーに要るのは製品と名前だけだ。

販売するものに合わせて、次の設定を決める。

| 決めること | 設定 | 既定 |
| --- | --- | --- |
| 1 つのライセンスのアクティベーションを、同時に何台のデバイスが保持できるか | `maxActivations` | 1 |
| ライセンスの有効期間と、その期間をライセンスの作成時から数えるか、最初のアクティベーションから数えるか | `duration`、`expirationBasis` | 期限なし、`fromIssue` |
| ネットワークにつながらないときなど、ライセンスファイルの期限が切れたあと、アプリが動き続けられる期間 | `gracePeriod` | 7 日 |
| 1 つのライセンスファイルの有効期間と、アプリがそれを更新する時期 | `tokenLifetime`、`refreshWindow` | 30 日、期限の 20 日前 |
| デバイスがライセンスのアクティベーションを解除できる回数の合計 | `deactivationLimit` | 無制限 |
| デバイスごとにアクティベーションするか、その時点でアプリを動かしているデバイスにサービスがシートをリースするか | `floating` | `none` |

時間は秒で指定する。

`floating` の値は次のとおりだ。

- `none`: デバイスごとにアクティベーションする（ノードロック）。
- `cloud`: サービスがシートをリースする（クラウドのフローティング）。[クラウドのフローティングのポリシーを作る](#クラウドのフローティングのポリシーを作る)のとおりだ。
- `onPremises`: サービスは受け付けるが、`none` と同じに扱う。`elm-server` のサーバーライセンスは、[elm-service でサーバーライセンスをアクティベーションする](activate-a-server-license-with-elm-service.md)のとおり、`licenseKind` が `server` のポリシーから作る。

- すべての設定は[ポリシーの設定](../explanation/activation.md#ポリシーの設定)に挙げている。
- それぞれの範囲は [`POST /v1/admin/policies`](../reference/administration-api.md#post-v1adminpolicies) にある。

どの設定も、[ポリシーを変える](#ポリシーを変える)のとおり、あとで変えられる。

## ノードロックのポリシーを作る

ノードロックのポリシーは、各ライセンスを、それをアクティベーションしたデバイスに紐付ける。このポリシーは、次のように決める。

- 1 つのライセンスを 3 台のデバイスで使える。
- 各ライセンスは、作成から 1 年（31,622,400 秒、366 日）有効だ。
- ライセンスファイルの期限が切れたあとも、アプリが 3 日（259,200 秒）動き続けられる。

ファイルを作って送る。

<!-- steps:file path=three-devices-policy.json -->
```json
{"productId":"<product-id>","name":"Standard, 3 devices","maxActivations":3,"duration":31622400,"gracePeriod":259200}
```

<!-- steps:run capture=three-devices-policy-id pattern="([0-9a-f]{8}-[0-9a-f-]{27})" -->
```shell
elm admin request POST /v1/admin/policies --body three-devices-policy.json --url http://127.0.0.1:8080
```

`elm` は、既定の値を含むすべての設定とともにポリシーを表示する。

```text
{"id":"01960000-0000-7000-8000-000000000203","productId":"01960000-0000-7000-8000-000000000101","name":"Standard, 3 devices","licenseKind":"standard","binding":"nodeLocked","maxActivations":3,"deactivationLimit":null,"expirationBasis":"fromIssue","duration":31622400,"tokenLifetime":2592000,"refreshWindow":1728000,"gracePeriod":259200,"fingerprintMatching":"any","cloneStrategy":"deny","floating":"none","leaseDuration":600,"overage":null,"borrowLimit":null,"borrowReturnLimit":2,"serverBorrowReturnLimit":10000,"clientInfoStrategy":"none","trialDuration":1209600,"trialDailyLimit":1000,"createdAt":"2026-01-15T09:30:00Z","updatedAt":"2026-01-15T09:30:00Z"}
```

`id` が、下の `<three-devices-policy-id>` だ。

このポリシーのライセンスは、チュートリアルのライセンスと同じようにアクティベーションする。ライセンスを作る。

<!-- steps:file path=three-devices-license.json -->
```json
{"policyId":"<three-devices-policy-id>","name":"Second customer","features":[{"code":"pro"}]}
```

<!-- steps:run -->
```shell
elm admin request POST /v1/admin/licenses --body three-devices-license.json --url http://127.0.0.1:8080
```

`elm` はライセンスを表示する。

```text
{"id":"01960000-0000-7000-8000-000000000302","productId":"01960000-0000-7000-8000-000000000101","policyId":"01960000-0000-7000-8000-000000000203","name":"Second customer","features":[{"code":"pro","ver":null,"seats":null,"expiresAt":null}],"maxActivations":null,"state":"active","createdAt":"2026-01-15T09:30:00Z","expiresAt":"2027-01-16T09:30:00Z","suspendedAt":null,"revokedAt":null,"meta":{},"deactivations":0,"key":"ELM-FAKE0-0000K-EY000-00001"}
```

- `expiresAt` は、ポリシーの `duration` により、作成の 366 日後になる。
- `maxActivations` は `null` で、ポリシーの値が使われる。

より多くのデバイスを購入した顧客には、ファイルに `"maxActivations":5` と書くなどして、ライセンスに独自の値を設定することもできる。

## クラウドのフローティングのポリシーを作る

`floating` を `cloud` にすると、ライセンスをアクティベーションしない。代わりに、次のようになる。

- サービスは、アプリを動かす各デバイスに、シートのリースを貸し出す。
- リースの期間は短く、アプリは動いているあいだリースを更新する。
- ライセンスは、機能ごとにシートの数を持つ。

リースについては[フローティングライセンス](../explanation/floating-licenses.md)で説明している。

次のポリシーは、10 分（600 秒、既定の値）のリースを作る。

<!-- steps:file path=floating-policy.json -->
```json
{"productId":"<product-id>","name":"Floating","floating":"cloud","leaseDuration":600}
```

<!-- steps:run capture=floating-policy-id pattern="([0-9a-f]{8}-[0-9a-f-]{27})" -->
```shell
elm admin request POST /v1/admin/policies --body floating-policy.json --url http://127.0.0.1:8080
```

レスポンスでは、次のようになっている。

- `floating` が `cloud` になる。
- `binding` は既定の `nodeLocked` のままだ。クラウドのフローティングのポリシーでは、デバイスがライセンスをどう保持するか（リースで保持する）を `floating` が決め、`binding` は使われない。

`id` が、下の `<floating-policy-id>` だ。

このポリシーのライセンスの各機能には、同時にリースを保持できるデバイスの台数である `seats` が要る。`pro` のシートを 5 つ持つライセンスを作る。

<!-- steps:file path=floating-license.json -->
```json
{"policyId":"<floating-policy-id>","name":"Team","features":[{"code":"pro","seats":5}]}
```

<!-- steps:run -->
```shell
elm admin request POST /v1/admin/licenses --body floating-license.json --url http://127.0.0.1:8080
```

`elm` は、機能に `"seats":5` を持つライセンスを表示する。

```text
{"id":"01960000-0000-7000-8000-000000000303","productId":"01960000-0000-7000-8000-000000000101","policyId":"01960000-0000-7000-8000-000000000204","name":"Team","features":[{"code":"pro","ver":null,"seats":5,"expiresAt":null}],"maxActivations":null,"state":"active","createdAt":"2026-01-15T09:30:00Z","expiresAt":null,"suspendedAt":null,"revokedAt":null,"meta":{},"deactivations":0,"key":"ELM-FAKE0-0000K-EY000-00002"}
```

アプリは、`ActivationClient` ではなく `LicenseClient` でリースを受ける。どちらも [.NET API](../reference/dotnet-api.md) で説明している。

## ポリシーを変える

変える設定だけを送る。次のファイルで、ノードロックのポリシーのデバイスを 5 台にし、猶予期間を 7 日（604,800 秒）にする。

<!-- steps:file path=policy-change.json -->
```json
{"maxActivations":5,"gracePeriod":604800}
```

<!-- steps:run -->
```shell
elm admin request PATCH /v1/admin/policies/<three-devices-policy-id> --body policy-change.json --url http://127.0.0.1:8080
```

`elm` は、変わったポリシーを表示する。

```text
{"id":"01960000-0000-7000-8000-000000000203","productId":"01960000-0000-7000-8000-000000000101","name":"Standard, 3 devices","licenseKind":"standard","binding":"nodeLocked","maxActivations":5,"deactivationLimit":null,"expirationBasis":"fromIssue","duration":31622400,"tokenLifetime":2592000,"refreshWindow":1728000,"gracePeriod":604800,"fingerprintMatching":"any","cloneStrategy":"deny","floating":"none","leaseDuration":600,"overage":null,"borrowLimit":null,"borrowReturnLimit":2,"serverBorrowReturnLimit":10000,"clientInfoStrategy":"none","trialDuration":1209600,"trialDailyLimit":1000,"createdAt":"2026-01-15T09:30:00Z","updatedAt":"2026-01-15T09:31:00Z"}
```

### 変更が反映されるとき

- 変更は、サービスが次に発行するライセンスファイルかリースから、そのポリシーのすべてのライセンスに反映される。
- 発行済みのファイルとリースは、期限が切れるまで元の値のままだ。

新しい `duration` は、次のライセンスに反映される。

- 変更のあとに作ったライセンス。
- `fromFirstActivation` のもとで、まだ期限のないライセンス。新しい `duration` は、次のアクティベーションかクラウドのリースのときに反映される。

すでに期限のあるライセンスは、その期限のままだ。

### 変えられない設定

`productId`、`licenseKind`、`binding` は変えられず、変えようとするとサービスは `ELM_INVALID_ARGUMENT` を返す。これらを変えるには、別のポリシーを作り、その下で新しいライセンスを作る。

## ポリシーを一覧する

製品のポリシーを、その設定とともに見るには、次のコマンドを打つ。

<!-- steps:run -->
```shell
elm admin request GET "/v1/admin/policies?productId=<product-id>" --url http://127.0.0.1:8080
```

レスポンスは 1 行の JSON で、ポリシーは `items` に入っている。

各リクエストは、[監査ログ](../reference/administration-api.md#監査ログ)のとおり、サービスの監査ログに残る。

## 関連するページ

- [ポリシーの設定](../explanation/activation.md#ポリシーの設定): 各設定が決めること。
- 管理 API の[ポリシーのルート](../reference/administration-api.md#ポリシーのルート): すべてのメンバー、その範囲、互いに整合していなければならない設定。
- [トライアルを提供する](offer-a-trial.md): トライアル用のポリシー。
