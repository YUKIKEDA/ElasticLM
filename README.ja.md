[English](README.md) | 日本語

# ElasticLM

.NET と C / C++ のアプリ向けのライセンス認証基盤。ベンダーは署名つきのライセンスを発行する。アプリはそれをオフラインで確かめるか、SaaS 型のサービスでアクティベーションするか、オンプレミスのライセンスサーバーから、フローティングライセンス（同時に使う数を制限するライセンス）のシートのリースを受ける。すべての部品が NativeAOT に対応し、実行ファイルはどれも単一バイナリで配られる。暗号はすべて .NET 自身のライブラリを使う。

> **状況:** 試験公開のあいだ、ElasticLM は [Releases のページ](https://github.com/YUKIKEDA/ElasticLM/releases)で GitHub のプレリリースとして配布する。

## できること

- **オフラインの検証。** ライセンスファイルは、ECDSA P-256 で署名したライセンストークンと、そのトークンに署名した鍵の証明書の 2 つを持つ。アプリは、組み込んだルート鍵で両方を確かめる。ネットワークは使わない。
- **アクティベーション。** SaaS 型のサービス `elm-service` は次のことをする。
  - ライセンスをデバイスのインストール鍵に紐付ける
  - デバイスの数を、ライセンスの上限まで数える
  - 期限の短いトークンを更新する
  - ファイルのやり取りによるオフラインのアクティベーションを扱う
  - トライアルを扱う
- **フローティングライセンス。** オンプレミスのサーバー `elm-server`（または `elm-service`）が、シートを短い期間だけリースし、自動で更新する。ネットワークから離れて使うために、シートを借用することもできる。両方のサーバーの利用ログには署名が付く。`elm-service` が利用ログを書くのは、`usageLog.directory` を設定したときだけだ。
- **運用。** `elm-service` は次のことをする。
  - 管理 API と管理画面を持つ
  - 管理者を OIDC でサインインさせる
  - 監査ログを残す
  - SQLite と PostgreSQL のどちらでも動く

## 配る物

| 配布物 | 形 | 使う人 |
| --- | --- | --- |
| `ElasticLM.Licensing` | NuGet パッケージ。オフラインの検証 | アプリ |
| `ElasticLM.Client` | NuGet パッケージ。アクティベーション、リース、借用、トライアル | アプリ |
| `libelasticlm` | NativeAOT の共有ライブラリと C ヘッダー | C と C++ のアプリ |
| `elm-server` | オンプレミスのフローティングライセンスサーバー。単一バイナリ | 顧客の管理者 |
| `elm-service` | 管理画面を持つ SaaS 型のアクティベーションサービス。単一バイナリとコンテナイメージ | ベンダー |
| `elm` | 鍵、ライセンス、管理 API、オンプレミスのサーバーを扱う CLI | ベンダーと顧客の管理者 |

`win-x64`、`win-arm64`、`linux-x64`、`linux-arm64`、`linux-musl-x64`、`osx-arm64`、`osx-x64` 向けに作る。

## 試す

`elm` は、[Releases のページ](https://github.com/YUKIKEDA/ElasticLM/releases)で「Pre-release」のラベルが付いたいちばん新しいリリースから入手する。自分のシステム向けのアーカイブ `elm-<version>-<RID>` を使う。使う前に、[Checking a download](SECURITY.md#checking-a-download) の手順でアーカイブを確かめる。各手順は、チュートリアル[ライセンスを発行して .NET のアプリで確かめる](docs/guide.ja/tutorials/verify-a-license-offline.md)に書いてある。

`elm` にパスを通し、ルート鍵と、ルート鍵で証明した署名鍵と、ライセンスを作る。そのあと、ライセンスを確かめる。

`elm` は、それぞれの秘密鍵をパスフレーズで暗号化する。パスフレーズは `ELM_KEY_PASSPHRASE` から読み、この変数がなければ尋ねる。

```shell
elm key root create --out root.key.pem --public-out root.pub.pem
elm key signing create --out signing.key.pem --public-out signing.pub.pem
elm key certify --root root.key.pem --public signing.pub.pem --use license --out signing.cert
elm license issue --signing-key signing.key.pem --certificate signing.cert --product acme-cad --license-id first-license --feature pro --expires 2099-12-31T00:00:00Z --trust root.pub.pem --out first.elmlic
elm license verify first.elmlic --trust root.pub.pem --product acme-cad --feature pro
```

ルート鍵は署名鍵を証明するためだけに使う。`root.key.pem` はオフラインに置く。アプリは `root.pub.pem` を組み込み、最後のコマンドと同じように `first.elmlic` を確かめる。

## 文書

ユーザー向けの文書は [`docs/guide/`](docs/guide/README.md) にあり、日本語版は [`docs/guide.ja/`](docs/guide.ja/README.md) にある。ElasticLM の仕組み、部品が互いをどう信頼するか、何から守るかを説明する。

各プレリリースには、そのプレリリースを説明する文書も `elasticlm-docs-<version>.zip` として入っている。

脆弱性の報告は [`SECURITY.md`](SECURITY.md) の手順で受け付ける。

## ライセンス

[MIT](LICENSE)
