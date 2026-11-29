# ElasticLM ドキュメント

ElasticLM を使うと、.NET や C/C++ アプリのベンダーは、ライセンスを発行し、顧客のマシンでそのライセンスを検証し、同時使用数を数えられる。このドキュメントの読者は、ライセンスを発行する人、アプリに検証を組み込む開発者、ライセンスサーバーを運用する管理者だ。自分が使うプラットフォームの知識は前提にする。

> **状況:** 試験公開のあいだ、ElasticLM は [Releases のページ](https://github.com/YUKIKEDA/ElasticLM/releases)で GitHub のプレリリースとして配布する。
>
> 各プレリリースには、そのプレリリースを説明するこのドキュメントが `elasticlm-docs-<version>.zip` として入っている。展開して、次のどちらかのファイルを開く。
>
> - `index.html`: 英語のページ。
> - `ja/index.html`: 日本語のページ。
>
> 全部のページは[ページの一覧](#ページの一覧)に挙げる。

## ドキュメントの構成

どのページも、次の 4 種類のどれかに当たる。いま必要なことに合った種類を選ぶとよい。

| 種類 | こんなときに読む |
| --- | --- |
| チュートリアル | 初めて使うので、手順に沿って動くところまで進めたい。 |
| ハウツーガイド | 署名鍵の入れ替えのように、やりたい作業が決まっている。 |
| リファレンス | コマンド、設定、フィールド、エラーコードの正確な名前を調べたい。 |
| 解説 | ある部分がどう動くのか、なぜそうなっているのか、何を防ぐのかを理解したい。 |

## どこから読むか

立場にかかわらず、最初に[概要](explanation/overview.md)を読む。各部分の名前と、誰がどれを運用するかが書いてある。そのあとは、自分の立場の一覧を読む。

### ライセンスを発行する場合（ベンダー）

すべてのライセンスを有効にする鍵を持ち、SaaS 型のサービスを運用することもある。

1. [ライセンスを発行して .NET のアプリで確かめる](tutorials/verify-a-license-offline.md): 鍵を作り、ライセンスを発行して確かめるチュートリアル。
2. [SaaS 型のアクティベーションサービスを動かして .NET のアプリをオンラインでアクティベーションする](tutorials/activate-an-app-online.md): `elm-service` を動かし、そこに製品、トライアル、ライセンスを作るチュートリアル。
3. [ライセンスサーバーを動かして .NET のアプリでフローティングライセンスのリースを受ける](tutorials/use-a-floating-license.md): シートを含むサーバーライセンスを発行し、そのシートをリースするサーバーを動かすチュートリアル。
4. 販売するライセンスについてのハウツーガイド:
   - [ポリシーを設定する](how-to/set-up-a-policy.md): 販売するライセンスの規則。
   - [トライアルを提供する](how-to/offer-a-trial.md): トライアル。
5. デバイスについてのハウツーガイド:
   - [ネットワークにつながらないデバイスをアクティベーションする](how-to/activate-a-device-without-a-network.md): サービスに一度もつながらないデバイス。
   - [デバイスのアクティベーションを解除する](how-to/deactivate-a-device.md): ライセンスを別のデバイスに移すこと。
6. 鍵についてのハウツーガイド:
   - [ルート鍵を安全に保管する](how-to/keep-the-root-key-safe.md): 署名鍵を証明する鍵の保管。
   - [署名鍵を入れ替える](how-to/rotate-the-signing-key.md): サービスが署名に使う鍵の入れ替え。
7. 失効についてのハウツーガイド:
   - [ライセンスを失効させる](how-to/revoke-a-license.md): ライセンスを完全に終わらせること。
   - [署名鍵を失効させる](how-to/revoke-a-signing-key.md): 漏れた署名鍵。
8. [サーバーライセンスを更新する](how-to/renew-a-server-license.md): サーバーライセンスを期限が切れる前に発行し直すことと、新しいファイルでは取り上げられないものについてのハウツーガイド。
9. [elm-service でサーバーライセンスをアクティベーションする](how-to/activate-a-server-license-with-elm-service.md): `elm-service` を通してサーバーライセンスを販売し、顧客のサーバーがそこでライセンスをアクティベーションして更新するようにするためのハウツーガイド。
10. `elm-service` の運用についてのハウツーガイド:
    - [リクエストのレートを制限する](how-to/limit-request-rates.md): `elm-service` のリクエストの上限。
    - [サービスをバックアップして復元する](how-to/back-up-and-restore-the-service.md): SQLite で動かすときのバックアップ。
    - [サービスをアップグレードする](how-to/upgrade-the-service.md): SQLite で動かすときのアップグレード。
11. `elm-service` をどこで動かすかについてのハウツーガイド:
    - [サービスをコンテナで動かす](how-to/run-the-service-in-a-container.md): `elm-service` をイメージから動かすこと。
    - [サービスを PostgreSQL で動かす](how-to/run-the-service-on-postgresql.md): 複数のノードが共有するデータベースで動かすこと。
12. [OIDC でサインインする](how-to/sign-in-with-oidc.md): API キーの代わりに、管理者が自社の ID プロバイダーでサインインできるようにするためのハウツーガイド。
13. [トラストチェーン](explanation/trust-chain.md): ルート鍵と署名鍵、その鍵を安全に保つ方法。
14. [ライセンスファイルと検証](explanation/license-files-and-verification.md): 何を発行し、アプリが何を確かめるか。
15. [アクティベーション](explanation/activation.md): SaaS 型のサービスがライセンスをデバイスに紐付ける仕組み。
16. [フローティングライセンス](explanation/floating-licenses.md): シート、リース、サーバーライセンス。
17. [セキュリティモデル](explanation/security-model.md): 何を守り、何を守らないか。ベンダーの責任は何か。

### ElasticLM をアプリに組み込む場合（開発者）

アプリにルート公開鍵を組み込み、ライセンス、アクティベーション、リースを確かめる。

1. [ライセンスを発行して .NET のアプリで確かめる](tutorials/verify-a-license-offline.md): ライセンスをオフラインで検証する .NET のアプリを作るチュートリアル。
2. [SaaS 型のアクティベーションサービスを動かして .NET のアプリをオンラインでアクティベーションする](tutorials/activate-an-app-online.md): トライアルを始め、ライセンスキーでアクティベーションする .NET のアプリを作るチュートリアル。
3. [ライセンスサーバーを動かして .NET のアプリでフローティングライセンスのリースを受ける](tutorials/use-a-floating-license.md): ライセンスサーバーからシートのリースを受け、シートを借用する .NET のアプリを作るチュートリアル。
4. [ライセンスを発行して C のアプリで確かめる](tutorials/verify-a-license-in-c.md): `libelasticlm` をリンクし、ライセンスをオフラインで検証する C のプログラムを作るチュートリアル。.NET でないアプリ向け。
5. うまくいかないときのハウツーガイド:
   - [エラーを処理する](how-to/handle-errors.md): アクティベーション、確認、トークンの更新が失敗したときに、アプリが何をするか。
   - [ネットワークがなくても動かす](how-to/run-without-a-network.md): ネットワークが使えないあいだに、アプリが何をするか。
6. [NativeAOT で発行する](how-to/publish-with-nativeaot.md): アプリを 1 つのネイティブ実行ファイルとして出荷することについてのハウツーガイド。
7. アプリのコードを載せたハウツーガイド:
   - [ネットワークにつながらないデバイスをアクティベーションする](how-to/activate-a-device-without-a-network.md): オフラインのアクティベーションとトークンの更新。
   - [デバイスのアクティベーションを解除する](how-to/deactivate-a-device.md): アクティベーション解除。
8. [署名鍵を失効させる](how-to/revoke-a-signing-key.md): ベンダーが署名鍵を失効させたときに、アプリのトラストストアに何を載せるかについてのハウツーガイド。
9. [ライセンスファイルと検証](explanation/license-files-and-verification.md): ライセンスファイルが何を持ち、アプリが何を確かめるか。
10. [デバイスとプルーフ](explanation/devices-and-proofs.md): デバイスを識別するインストール鍵。
11. 次のうち、製品で使うほう:
    - [アクティベーション](explanation/activation.md)
    - [フローティングライセンス](explanation/floating-licenses.md)
12. [セキュリティモデル](explanation/security-model.md): アプリが確かめなければならないことと、アプリでは防げないこと。
13. アプリに組み込むライブラリのすべての型、関数、オプション:
    - [.NET API](reference/dotnet-api.md)
    - [C API](reference/c-api.md)

### 組織のライセンスサーバーを運用する場合（顧客の管理者）

組織のシートをリースする `elm-server` を運用する。

1. [ライセンスサーバーを動かして .NET のアプリでフローティングライセンスのリースを受ける](tutorials/use-a-floating-license.md): サーバーライセンスを使って `elm-server` を準備し、サーバーが何をリースするかを確かめるチュートリアル。
2. [サーバーライセンスを更新する](how-to/renew-a-server-license.md): ベンダーの新しいサーバーライセンスを、動いているサーバーに読み込ませることについてのハウツーガイド。
3. [elm-service でサーバーライセンスをアクティベーションする](how-to/activate-a-server-license-with-elm-service.md): ベンダーのライセンスキーでサーバーをアクティベーションし、そのライセンスをオンラインかファイルで更新することについてのハウツーガイド。
4. [elm-server を OS のサービスとして動かす](how-to/run-elm-server-as-a-system-service.md): サーバーを次のように動かすためのハウツーガイド:
   - systemd、launchd、Windows のサービスコントロールマネージャーの下で動かす
   - 専用のフォルダーで動かす
   - Linux と macOS では、専用のアカウントで動かす
5. [借用を制限する](how-to/limit-borrowing.md): 借用を短くすることと、通常のリースのためにシートを残すことについてのハウツーガイド。
6. [自分の TLS 証明書を使う](how-to/use-your-own-tls-certificate.md): 組織の CA が発行した証明書と、そのときアプリのマシンが何を信頼しなければならないかについてのハウツーガイド。
7. [利用ログを検証する](how-to/verify-the-usage-log.md): サーバーが署名したログを確かめることと、そのコピーを取っておくことについてのハウツーガイド。
8. [署名鍵を失効させる](how-to/revoke-a-signing-key.md#ライセンスサーバーで鍵を失効させる): ベンダーが署名鍵を失効させたときに、サーバーで何を設定するかについてのハウツーガイド。
9. [フローティングライセンス](explanation/floating-licenses.md): リース、借用、サーバーを再起動したときに何が起きるか。
10. [デバイスとプルーフ](explanation/devices-and-proofs.md): クライアントが自分の身元を証明する方法。
11. [セキュリティモデル](explanation/security-model.md): サーバーの鍵とログが何を守るか。

### 販売や課金のシステムを連携する場合（ベンダーのシステム）

システムは API キーを使って、SaaS 型のサービスの管理 API を呼び出す。

1. [SaaS 型のアクティベーションサービスを動かして .NET のアプリをオンラインでアクティベーションする](tutorials/activate-an-app-online.md): API キーを使い、管理 API で製品、そのポリシー、ライセンスを作るチュートリアル。
2. システムが呼び出す API についてのハウツーガイド:
   - [ポリシーを設定する](how-to/set-up-a-policy.md): ポリシーを作る呼び出し。
   - [トライアルを提供する](how-to/offer-a-trial.md): トライアルを作る呼び出し。
   - [デバイスのアクティベーションを解除する](how-to/deactivate-a-device.md): デバイスのアクティベーションを解除する呼び出し。
   - [ライセンスを失効させる](how-to/revoke-a-license.md): ライセンスを失効させる呼び出し。
3. [アクティベーション](explanation/activation.md): サービスから見た製品、ポリシー、ライセンス、デバイス。
4. [セキュリティモデル](explanation/security-model.md): API キー、ロール、監査ログ。
5. [管理 API](reference/administration-api.md): システムが呼び出すすべてのルートと、そのリクエストとレスポンス。

### なぜこう作られているか

ElasticLM がなぜこう作られているのかは、[設計上の選択](explanation/design-choices.md)で説明している。

### リファレンス

正確な名前を調べるときは、次のページを使う。

- [elm コマンドリファレンス](reference/elm-cli.md)
- [elm-server の設定](reference/server-configuration.md)
- [elm-service の設定](reference/service-configuration.md)
- [管理 API](reference/administration-api.md)
- [デバイスのプロトコル](reference/device-protocol.md)
- [トークンとファイルの形式](reference/formats.md)
- [エラーコード](reference/error-codes.md)
- [ログ](reference/logs.md)
- [.NET API](reference/dotnet-api.md)
- [C API](reference/c-api.md)

## ページの一覧

チュートリアル:

- [ライセンスを発行して .NET のアプリで確かめる](tutorials/verify-a-license-offline.md)
- [SaaS 型のアクティベーションサービスを動かして .NET のアプリをオンラインでアクティベーションする](tutorials/activate-an-app-online.md)
- [ライセンスサーバーを動かして .NET のアプリでフローティングライセンスのリースを受ける](tutorials/use-a-floating-license.md)
- [ライセンスを発行して C のアプリで確かめる](tutorials/verify-a-license-in-c.md)

ハウツーガイド:

- [ポリシーを設定する](how-to/set-up-a-policy.md)
- [トライアルを提供する](how-to/offer-a-trial.md)
- [ネットワークにつながらないデバイスをアクティベーションする](how-to/activate-a-device-without-a-network.md)
- [デバイスのアクティベーションを解除する](how-to/deactivate-a-device.md)
- [ルート鍵を安全に保管する](how-to/keep-the-root-key-safe.md)
- [署名鍵を入れ替える](how-to/rotate-the-signing-key.md)
- [ライセンスを失効させる](how-to/revoke-a-license.md)
- [署名鍵を失効させる](how-to/revoke-a-signing-key.md)
- [自分の TLS 証明書を使う](how-to/use-your-own-tls-certificate.md)
- [サーバーライセンスを更新する](how-to/renew-a-server-license.md)
- [借用を制限する](how-to/limit-borrowing.md)
- [利用ログを検証する](how-to/verify-the-usage-log.md)
- [エラーを処理する](how-to/handle-errors.md)
- [ネットワークがなくても動かす](how-to/run-without-a-network.md)
- [NativeAOT で発行する](how-to/publish-with-nativeaot.md)
- [リクエストのレートを制限する](how-to/limit-request-rates.md)
- [サービスをバックアップして復元する](how-to/back-up-and-restore-the-service.md)
- [サービスをアップグレードする](how-to/upgrade-the-service.md)
- [サービスをコンテナで動かす](how-to/run-the-service-in-a-container.md)
- [サービスを PostgreSQL で動かす](how-to/run-the-service-on-postgresql.md)
- [OIDC でサインインする](how-to/sign-in-with-oidc.md)
- [elm-service でサーバーライセンスをアクティベーションする](how-to/activate-a-server-license-with-elm-service.md)
- [elm-server を OS のサービスとして動かす](how-to/run-elm-server-as-a-system-service.md)

リファレンス:

- [elm コマンドリファレンス](reference/elm-cli.md)
- [elm-server の設定](reference/server-configuration.md)
- [elm-service の設定](reference/service-configuration.md)
- [管理 API](reference/administration-api.md)
- [デバイスのプロトコル](reference/device-protocol.md)
- [トークンとファイルの形式](reference/formats.md)
- [エラーコード](reference/error-codes.md)
- [ログ](reference/logs.md)
- [.NET API](reference/dotnet-api.md)
- [C API](reference/c-api.md)

解説:

- [概要](explanation/overview.md)
- [トラストチェーン](explanation/trust-chain.md)
- [ライセンスファイルと検証](explanation/license-files-and-verification.md)
- [アクティベーション](explanation/activation.md)
- [フローティングライセンス](explanation/floating-licenses.md)
- [デバイスとプルーフ](explanation/devices-and-proofs.md)
- [セキュリティモデル](explanation/security-model.md)
- [設計上の選択](explanation/design-choices.md)

## ほかの資料

- 脆弱性の報告と、ダウンロードしたファイルの確かめ方: [SECURITY.md](https://github.com/YUKIKEDA/ElasticLM/blob/main/SECURITY.md)。
- `elm-service` のコンテナイメージ:
  - ビルドのしかたと確かめ方: [docs/container.md](https://github.com/YUKIKEDA/ElasticLM/blob/main/docs/container.md)。プレリリースはイメージを push しない。
  - 動かし方: [サービスをコンテナで動かす](how-to/run-the-service-in-a-container.md)。
