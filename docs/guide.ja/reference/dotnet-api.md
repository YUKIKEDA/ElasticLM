---
sidebar_position: 9
---

# .NET API

このページは、.NET のアプリに組み込む 2 つの NuGet パッケージの公開 API をまとめたものだ。`ElasticLM.Licensing` は、ライセンスファイルとリーストークンをオフラインで検証する。`ElasticLM.Client` は、`elm-service` でデバイスをアクティベーションし、そのライセンスファイルを保存し、`elm-server` か `elm-service` からシートのリースを受ける。型、メソッド、オプションを調べるアプリ開発者に向けている。パッケージの入手方法は、最初のチュートリアルの[始める前に](../tutorials/verify-a-license-offline.md#始める前に)にある。すべての型とメンバーに XML ドキュメントがあり、パッケージに含まれていて IDE に表示される。このページでは各型を 1 行で説明し、入り口になる型はもっと詳しく説明する。

どんな確認をなぜするのかは、次のページで説明している。

- [ライセンスファイルと検証](../explanation/license-files-and-verification.md)
- [アクティベーション](../explanation/activation.md)
- [フローティングライセンス](../explanation/floating-licenses.md)

## 失敗の伝え方

ライセンス、トークン、サーバーのレスポンスが確認に通らなくても、中身が何であれ例外は投げない。失敗は値として返る。

| 戻り値 | 成功 | 失敗 |
| --- | --- | --- |
| `LicenseVerificationResult` | `License` と `InGracePeriod` を持つ `LicenseVerificationResult.Valid` | `Error` を持つ `LicenseVerificationResult.Invalid` |
| `LeaseVerificationResult` | `Lease` を持つ `LeaseVerificationResult.Valid` | `Error` を持つ `LeaseVerificationResult.Invalid` |
| `ActivationResult` | `License`（`VerifiedLicense`）と `InGracePeriod`（`bool`）を持つ `ActivationResult.Activated` | `Error` と `RetryAfter`（`TimeSpan?`）を持つ `ActivationResult.Failed` |
| `OfflineRequestResult` | `File` と `Replaced` を持つ `OfflineRequestResult.Created` | `Error` を持つ `OfflineRequestResult.Failed` |
| `LeaseResult` | `Lease` を持つ `LeaseResult.Acquired` | `Error` と `RetryAfter`（`TimeSpan?`）を持つ `LeaseResult.Failed` |
| `Task<LicenseError?>` | `null` | その `LicenseError` |
| `bool` と `out LicenseError?`（`TryCreate`、`TryVerify`） | `true` | `false` とそのエラー |

どの結果の型もこの 2 つの場合しか持たないので、`switch` でこの 2 つを扱えば漏れはない。

`Error` は `LicenseError` だ。

- `Code` は `ErrorCode` の値。
- `WireName` はその名前（`ELM_EXPIRED` など）。
- `Message` は人が読むための英語の一文。鍵の情報やトークン全体を含むことはない。

[エラーコード](error-codes.md)に、すべてのコードと、アプリに返す前にクライアントが自分で再試行するコードを挙げている。

`RetryAfter` は `TimeSpan?` で、サーバーがレスポンスの `Retry-After` ヘッダーで求めた待ち時間だ。求めていなければ `null` になる。`ELM_SERVER_RECOVERING` や `ELM_RATE_LIMITED` のときに、サーバーは待ち時間を求める。クライアントは自分では待たない。

`ActivationClient` と `LicenseClient` は、読むレスポンスのどれにも上限を置く。

- リクエストを送ってから 30 秒以内に、本文を含むレスポンスの全体が届かなければ、そのリクエストは `ELM_NETWORK_ERROR` で終わる。30 秒は、オプションの `TimeProvider` で数える。
- 本文が 256 KiB より大きいレスポンスは、HTTP の状態にかかわらず `ELM_MALFORMED` になる。クライアントは、そのレスポンスのほかの部分を読まないので、`RetryAfter` は `null` になる。

例外は、呼び出し方の誤りにだけ使う。

- `ArgumentException`: 空の引数や正しくない引数。製品 ID や URL など。
- `ArgumentOutOfRangeException`: 1 より少ないシート数、1 秒より短い借用の期間、範囲外の時刻のずれ。
- `ArgumentNullException`: `null` の引数、またはオプションの `ServerUrl`、`Trust`、`TimeProvider` が `null`。
- `ObjectDisposedException`: クライアントを破棄したあとの呼び出し。

各メンバーの XML ドキュメントに、そのメンバーが投げる例外を書いている。

## `ElasticLM.Licensing`

検証のライブラリ。.NET の基本クラスライブラリのほかには何にも依存せず、ネットワークを使わない。

| 型 | 種類 | 説明 |
| --- | --- | --- |
| `CloneStrategy` | 列挙型 | クローンしたインストールを検出したときにサーバーがどうするか。`Deny`（止めて `ELM_CLONE_DETECTED` を返す）か `Flag`（記録して、通常どおり返す）。 |
| `ErrorCode` | 列挙型 | ElasticLM のすべてのエラーコードと、その番号（`Ok` は 0、`Malformed` は 2）。番号と名前は、一度公開したら変えない。 |
| `ErrorCodes` | 静的クラス | `ErrorCode` と通信で使う名前を相互に変換する。`ToWireName` と `TryParseWireName`。 |
| `FileClockGuard` | クラス | 最後に確認した時刻をファイルに保存する時刻巻き戻し対策。[後述](#fileclockguard)。 |
| `HttpTargetUri` | 静的クラス | `Normalize` は、[プルーフ（所有証明）](../explanation/devices-and-proofs.md#プルーフ)が署名するリクエストの URI の形を返す。スキームとホストは小文字にし、既定のポートを省き、パーセントエンコードは大文字にし、クエリとフラグメントを除く。 |
| `IClockGuard` | インターフェース | 時刻巻き戻し対策。`Observe` は、現在時刻を最後に確認した時刻と比べ、確認に通ればその時刻を記録する。`AcceptServerTime` は、オンラインでのアクティベーション、トライアル、トークンの更新のあとにサービスの時刻を受け取る（既定では何もしない）。 |
| `InstallationIdentity` | クラス | デバイスに紐付いたライセンスのための、このインストール。インストール鍵の[サムプリント](../explanation/devices-and-proofs.md#インストール鍵)と、現在のマシンフィンガープリントを持つ。[後述](#installationidentity)。 |
| `KeyIds` | 静的クラス | `Of` は P-256 の鍵の鍵 ID を返す。鍵の JWK サムプリント（RFC 7638）を base64url にしたものだ。 |
| `LeaseExpectation` | レコード | リースが対象としていなければならないもの。`ProductId` と `InstallationKeyThumbprint`。 |
| `LeaseVerificationResult` | 抽象レコード | リースの確認の結果。`Valid` の場合は `VerifiedLease`（`Lease`）を、`Invalid` の場合は `LicenseError`（`Error`）を持つ。 |
| `LeaseVerifier` | クラス | オンプレミスのサーバーか `elm-service` から受け取ったリーストークンを確かめる。[後述](#leaseverifier)。 |
| `LicensedFeature` | レコード | 検証したライセンスの機能。メンバーは表の下に挙げる。 |
| `LicenseError` | レコード | 確認に失敗した理由。`Code`、`Message`、`WireName`。 |
| `LicenseKind` | 列挙型 | ライセンスの種類。`Standard`、`Trial`、`Server` のいずれか。 |
| `LicenseRequirement` | レコード構造体 | アプリがライセンスに求めること。メンバーは表の下に挙げる。 |
| `LicenseVerificationResult` | 抽象レコード | `LicenseVerifier.Verify` の結果。`Valid` と `Invalid` の 2 つの場合があり、表の下で説明する。 |
| `LicenseVerifier` | クラス | ライセンスファイルをオフラインで検証する。[後述](#licenseverifier)。 |
| `LicenseVerifierOptions` | クラス | `LicenseVerifier` と `LeaseVerifier` のオプション。[後述](#licenseverifier)。 |
| `MachineFingerprint` | 静的クラス | `Compute` は、製品ごとのこのマシンのフィンガープリントを返す。それぞれ小文字の 16 進数 32 文字だ。OS がマシン ID を返さないとき（たとえば `/etc/machine-id` のないコンテナ）は空のリストを返す。OS の ID はプロセスごとに 1 回だけ読む。 |
| `ServerIdentity` | クラス | クライアントから見たオンプレミスのサーバー。検証したサーバーライセンスと、サーバーの鍵の鍵 ID を持つ。[後述](#serveridentity)。 |
| `StatelessClockGuard` | クラス | 状態を持たない時刻巻き戻し対策で、`StatelessClockGuard.Instance` として使う。どの時刻も受け入れるので、時計を戻しても検出しない。それでも、未来に発行されたトークンは検証側が拒否する。 |
| `TokenTypes` | 静的クラス | `typ` ヘッダーの値を定数で持つ。`KeyCertificate`（`elm-cert+jws`）、`License`（`elm-license+jws`）、`Lease`（`elm-lease+jws`）、`Proof`（`elm-proof+jws`）、`ActivationRequest`（`elm-actreq+jws`）、`DeactivationProof`（`elm-deact+jws`）、`Log`（`elm-log+jws`）。 |
| `TrustStore` | クラス | アプリが信頼するベンダーのルート鍵と、失効させた鍵 ID。[後述](#truststore)。 |
| `VerifiedLease` | クラス | すべての確認に通ったリーストークン。作れるのは `LeaseVerifier` だけだ。持つものは表の下に挙げる。 |
| `VerifiedLicense` | クラス | すべての確認に通ったライセンス。クレームを型付きで持つ。クレームは表の下に挙げる。作れるのは `LicenseVerifier` だけなので、これを持つコードは確認に通ったと分かる。 |

`LicensedFeature` のメンバー:

- `Id`。
- `VersionRange`: すべてのバージョンなら `null`。
- `Seats`: サーバーライセンスだけ。
- `ExpiresAt`: 機能自体の有効期限、または `null`。
- `CoversVersion`: 下で説明する。

`LicenseRequirement` のメンバー:

- `ProductId`。
- `Kind`。オプションで無効にしない限り、`Standard` はトライアルも受け入れる。
- `FeatureId`: `null` なら機能を確かめない。
- `FeatureVersion`: `major.minor[.patch]`。`null` ならバージョンを確かめない。
- `Installation`: デバイスに紐付かないライセンスだけを使うアプリでは `null`。

`LicenseVerificationResult` の場合:

- `Valid` は、`VerifiedLicense`（`License`）と、有効期限を過ぎて猶予期間内にあるかどうか（`InGracePeriod`）を持つ。
- `Invalid` は、最初に失敗した確認の `LicenseError`（`Error`）を持つ。

`VerifiedLease` が持つもの:

- 各 ID、機能、シート数。
- 紐付いたインストール鍵。
- 借用かどうか。
- シーケンス番号。
- 応えたリクエストのプルーフの `jti`（`AnsweredProofId`）。
- 発行時刻と有効期限。
- トークンそのもの。

`LicensedFeature.CoversVersion(string version)`:

- `VersionRange` がそのバージョンを許すかを返す。バージョンと範囲は、`LicenseVerifier` と同じように読む。
- `major.minor[.patch]` の形でないバージョンには `false` を返す（`LicenseVerifier.Verify` は、この場合 `ArgumentException` を投げる）。
- `VersionRange` が `null` なら、その形のバージョンすべてに `true` を返す。
- `null` には `ArgumentNullException` を投げる。
- `LicenseClient` は、オンプレミスのサーバーからの取得と借用のたびに、すでにこのメソッドでバージョンを確かめている。そのため、クライアントを使うアプリが、リースのために呼ぶ必要はない。

`VerifiedLicense` のクレーム:

- ライセンス ID、製品、種類、機能、トークン ID、署名鍵の ID。
- 発行時刻、有効期限、猶予期間、トークンの更新を始める期間。
- 紐付け、シーケンス番号、応えたリクエストの ID、アクティベーション ID。
- サーバーライセンスでは、リースの期間、借用の上限、超過の割合、クローンへの対応。
- ベンダーの `Metadata`。

### `TrustStore`

アプリが信頼するルート鍵と、失効させた鍵 ID。アプリに組み込んだルート公開鍵から作る。その理由は[トラストストア](../explanation/trust-chain.md#トラストストア)で説明している。公開のコンストラクターはない。`Create` は、ルート鍵の数にも失効させた鍵 ID の数にも上限を設けない。[C API](c-api.md) は、ルート鍵を 1 から 16 個、失効させた鍵 ID を 0 から 1024 個受け取る。

| メソッド | 引数 | 戻り値 | 動作 |
| --- | --- | --- | --- |
| `Create` | `ReadOnlySpan<string> rootPublicKeysPem`、`ReadOnlySpan<string> revokedKeyIds` | `TrustStore` | 1 つ以上の P-256 公開鍵からトラストストアを作る。鍵はそれぞれ PEM の `PUBLIC KEY` ブロック 1 つで渡す。失効させた鍵 ID の扱いと、投げる例外は表の下に書く。 |

失効させた鍵 ID の扱い:

- 失効させた鍵 ID で署名したライセンストークンや、`elm-service` のリーストークンは、`ELM_KEY_REVOKED` で失敗する。
- 失効させた鍵 ID が署名した鍵証明書や、失効させた鍵 ID のために発行した鍵証明書は、信頼できないものとして飛ばす。そのため、ほかに鍵証明書のないトークンは `ELM_UNTRUSTED_KEY` で失敗する。

`Create` が投げる例外:

- `ArgumentException`: ルート鍵が 1 つもない、鍵が 1 つの PEM ブロックに入った P-256 公開鍵でない、同じ鍵を 2 回渡した、ルート鍵が `null`、失効させた鍵 ID が空、のどれか。
- `ArgumentNullException`: 失効させた鍵 ID が `null`。

| プロパティ | 型 | 説明 |
| --- | --- | --- |
| `RootKeyIds` | `IReadOnlyCollection<string>` | 信頼するルート鍵の鍵 ID。 |

### `LicenseVerifier`

ライセンスファイルをオフラインで検証する。[確かめる順序](../explanation/license-files-and-verification.md#確かめる順序)に書いた順に 1 つずつ確かめ、最初に失敗した確認を返す。

| コンストラクター | 引数 |
| --- | --- |
| `LicenseVerifier` | `TrustStore trust`、`TimeProvider time`、`IClockGuard clockGuard`、`LicenseVerifierOptions? options = null` |

オプションはコピーする。`null` なら既定値を使う。コンストラクターは、時刻のずれが負か 1 時間を超えるときは `ArgumentOutOfRangeException` を投げる。

| メソッド | 引数 | 戻り値 | 動作 |
| --- | --- | --- | --- |
| `Verify` | `ReadOnlySpan<byte> licenseFile`、`LicenseRequirement requirement` | `LicenseVerificationResult` | ライセンスファイルのバイト列を、アプリが求めることに照らして検証する。`ArgumentException` を投げるのは、求める製品 ID が空のときと、求める機能のバージョンが `major.minor[.patch]` の形でないときだけだ。 |

オプションは `LicenseVerifierOptions` で指定する（どのプロパティにも公開の `set` がある。コンストラクターが値をコピーするので、あとから変えても反映されない）。

| プロパティ | 型 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `ClockSkew` | `TimeSpan` | 5 分 | いいえ | このマシンと発行元のあいだで許す時刻のずれ。0 から `LicenseVerifierOptions.MaxClockSkew`（1 時間）まで。コンストラクターが確かめる。 |
| `AcceptTrialAsStandard` | `bool` | `true` | いいえ | `LicenseKind.Standard` を求めたときに、トライアルのライセンスも受け入れるかどうか。 |

下のコードは、[ライセンスを発行して .NET のアプリで確かめる](../tutorials/verify-a-license-offline.md)で作るアプリのうち検証する部分で、アプリが呼ぶ順に並んでいる。このアプリは、ルート公開鍵のファイルとライセンスファイルをコマンドラインで受け取り、製品 `acme-cad` とその機能 `pro` を求める。製品と機能は、定数 `ProductId` と `FeatureId` に持っている。

<!-- sample: samples/VerifyOffline/Program.cs#verify -->
```csharp
TrustStore trust = TrustStore.Create([File.ReadAllText(args[0])], revokedKeyIds: []);
var verifier = new LicenseVerifier(trust, TimeProvider.System, StatelessClockGuard.Instance);
var requirement = new LicenseRequirement(ProductId, LicenseKind.Standard, FeatureId, FeatureVersion: null, Installation: null);
LicenseVerificationResult result = verifier.Verify(File.ReadAllBytes(args[1]), requirement);
```

このサンプルは `StatelessClockGuard` を渡している。これは状態を持たないので、時計を戻しても検出しない。状態を持つ時刻巻き戻し対策（`FileClockGuard` か、`ElasticLM.Client` の `InstallationClockGuard`）が何を検出し、何を検出しないかは、[時刻巻き戻しの検出と、その限界](../explanation/license-files-and-verification.md#時刻巻き戻しの検出とその限界)で説明している。

### `LeaseVerifier`

リーストークンを、受け取ったときと、借用したリースを使う前に確かめる。確認の内容は[クライアントがリースごとに確かめること](../explanation/floating-licenses.md#クライアントがリースごとに確かめること)に挙げている。`ElasticLM.Client` がすべてのリースでこれを実行するので、クライアントを使うアプリは呼ばなくてよい。

| コンストラクター | 引数 |
| --- | --- |
| `LeaseVerifier` | `TrustStore trust`、`TimeProvider time`、`IClockGuard clockGuard`、`LicenseVerifierOptions? options = null` |

コンストラクターは、時刻のずれが負か 1 時間を超えるときは `ArgumentOutOfRangeException` を投げる。

| メソッド | 引数 | 戻り値 | 動作 |
| --- | --- | --- | --- |
| `VerifyOnPremises` | `string leaseToken`、`ServerIdentity server`、`LeaseExpectation expect` | `LeaseVerificationResult` | オンプレミスのサーバーから受け取ったリースを確かめる。確かめることは表の下に挙げる。 |
| `VerifyHosted` | `string leaseToken`、`IReadOnlyList<string> certificates`、`LeaseExpectation expect` | `LeaseVerificationResult` | `elm-service` から受け取ったリースを確かめる。確かめることは表の下に挙げる。 |

`VerifyOnPremises` は、リースについて次のことを確かめる。

- サーバーの鍵で署名されている。
- サーバーの現在のサーバーライセンスのもとで発行された。
- この製品とインストール鍵のためのものである。
- サーバーライセンスの機能、シート数、リースの期間か借用の上限、有効期限の範囲内にある。
- 機能自体の有効期限より後に終わらない。
- 未来に発行されていない。
- 時刻巻き戻し対策に通る。
- 期限が切れていない。

`VerifyHosted` は、リースについて次のことを確かめる。

- リースと一緒に送られた 1 から 4 個の鍵証明書のどれかが、信頼するルート鍵のもとでリース用に証明した鍵で署名されている。
- その鍵が失効していない。
- その鍵証明書の有効期間内に発行された。
- この製品とインストール鍵のためのものである。
- 未来に発行されていない。
- 時刻巻き戻し対策に通る。
- 期限が切れていない。

オプションには同じ型の `LicenseVerifierOptions` を受け取るが、コピーするのは `ClockSkew` だけだ。`AcceptTrialAsStandard` はリースには影響しない。

### `InstallationIdentity`

ノードロックのライセンスが一致しなければならないインストール。`LicenseRequirement.Installation` に渡す。紐付けの確認は[ライセンスファイルと検証](../explanation/license-files-and-verification.md#製品機能マシンへの紐付け)に書いている。

| コンストラクター | 引数 |
| --- | --- |
| `InstallationIdentity` | `string keyThumbprint`、`IReadOnlyList<string> fingerprints` |

フィンガープリントのリストは空でもよい。コンストラクターは、サムプリントが空なら `ArgumentException` を、どちらかの引数が `null` なら `ArgumentNullException` を投げる。

| プロパティ | 型 | 説明 |
| --- | --- | --- |
| `KeyThumbprint` | `string` | インストール鍵のサムプリント。トークンの `cnf.jkt` と比べる。 |
| `Fingerprints` | `IReadOnlyList<string>` | マシンフィンガープリント。トークンの `fp` と比べる。 |

それぞれの部分は次のメンバーから得る。

| 部分 | パッケージ | メンバー |
| --- | --- | --- |
| インストール鍵とそのサムプリント | `ElasticLM.Client` | `InstallationKeyStore.TryLoadOrCreate` か `TryLoad` が `InstallationKey` を返す。その `Thumbprint` プロパティがサムプリントだ。 |
| 識別情報の全体 | `ElasticLM.Client` | メソッド `InstallationKey.Identity(IReadOnlyList<string> fingerprints)` が、鍵のサムプリントとそのフィンガープリントを持つ `InstallationIdentity` を返す。 |
| マシンフィンガープリント | `ElasticLM.Licensing` | `MachineFingerprint.Compute(string productId)`。 |
| 任意の P-256 の鍵のサムプリント | `ElasticLM.Licensing` | `KeyIds.Of(ECDsa key)`。 |

`ElasticLM.Licensing` は、インストール鍵を作りも保存もしない。このパッケージだけを使うアプリは、フィンガープリントだけに紐付いたライセンス（`cnf` のない `fp`）なら検証できる。鍵に紐付いたライセンス（`cnf`）は、アプリが自分で保存する鍵のサムプリントがあるときだけ検証できる。

### `FileClockGuard`

アプリが渡したパスのファイルに、最後に確認した時刻を保存する時刻巻き戻し対策。既定のパスはない。`IDisposable` ではない。

| コンストラクター | 引数 |
| --- | --- |
| `FileClockGuard` | `string path`、`ECDsa? installationKey = null` |

`path` のフォルダーは存在していなければならない。コンストラクターは、`path` が空なら `ArgumentException` を投げる。

鍵:

- 秘密鍵の部分を含む P-256 の鍵を渡すと、その鍵で状態に署名し、署名の検証に失敗した状態は存在しないものとして扱う。
- 鍵はコピーも破棄もしないので、この時刻巻き戻し対策を使うあいだ、鍵を使える状態にしておく必要がある。
- 鍵を渡さなければ状態に署名しないので、ファイルに書き込める人なら誰でも時刻巻き戻し対策をリセットできる。

状態の読み書き:

- 状態がない、書き換えられている、または読めないときは、トークンの発行時刻と、時刻巻き戻し対策がメモリに持つ時刻を代わりに使う。
- ファイルに書き込めないときは、時刻をメモリにだけ持ち、60 秒後にもう一度書き込もうとする。
- Linux と macOS では、状態のファイルを読めるのは、それを書いたユーザーだけだ（モード `0600`）。
- 書き込みには、同じフォルダーに作る一時ファイル `<file>.<16 uppercase hex digits>.tmp`（`.tmp` の直前は 16 進数の大文字 16 文字）を使う。そのため、アプリを動かすユーザーがそのフォルダーにファイルを作れなければ、時刻はメモリにだけ持つ。
- 書き込む前には毎回、前の書き込みで残った一時ファイルのうち、いまほかの書き込みが開いていないものを、1 回に 1,000 個まで消す。

守られない場合が 2 つある。

- Linux と macOS では、書いている最中の一時ファイルをこの掃除から守るのはファイルのロックだ。次のとき、.NET はロックを取らない。
  - NFS、SMB、CIFS と、種類の分からないファイルシステムの上。
  - 環境変数 `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` が `1` か `true` のとき。
  - 一時ファイルを作った直後のごく短いあいだ。

  そのとき掃除は、ほかの書き込みの一時ファイルを消すことがある。消された書き込みは、書き込めなかったときと同じになり、状態は変わらず、60 秒後にもう一度書き込もうとする。
- Windows では、書き込みが状態を置き換えた直後のごく短いあいだ、ほかのプロセスは状態のファイルを読めず、状態がないものとして扱う。

`InstallationKey` の `ECDsa` は公開されていない。`ElasticLM.Client` のインストール鍵で状態に署名するには、`InstallationKey.CreateClockGuard(string path)` を呼ぶ。これが返す `InstallationClockGuard` は、鍵の自分用のコピーを持って `FileClockGuard` と同じように状態を保存し、破棄されるとそのコピーを消す。

### `ServerIdentity`

クライアントから見たオンプレミスのサーバー。`LicenseClient` は、使うサーバーごとにこれを作る。`LeaseVerifier.VerifyOnPremises` で自分でリースを確かめるアプリは、次のメソッドで作る。使い終わったら破棄する。

| メソッド | 引数 | 戻り値 | 動作 |
| --- | --- | --- | --- |
| `TryVerify` | `LicenseVerifier verifier`、`ReadOnlySpan<byte> licenseFile`、`ReadOnlySpan<byte> publicKeyJwk`、`string productId`、`out ServerIdentity? identity`、`out LicenseError? error` | `bool` | サーバーライセンスのファイルを、指定した製品の、種類が `Server` のライセンスとして検証する。また、JWK で渡したサーバーの公開鍵のサムプリントが、ライセンスの `cnf.jkt` と一致することを求める。ライセンスのフィンガープリントは比べない。サーバーが自分のマシンで確かめるからだ。 |
| `TryCreate` | `VerifiedLicense license`、`ReadOnlySpan<byte> publicKeyJwk`、`out ServerIdentity? identity`、`out LicenseError? error` | `bool` | 検証済みのサーバーライセンスから作る。 |
| `Dispose` | なし | `void` | サーバーの鍵を解放する。 |

`TryVerify` と `TryCreate` の失敗:

- `TryVerify` は、検証に失敗すればそのエラーで、鍵が P-256 の JWK でなければ `ELM_MALFORMED` で、別の鍵なら `ELM_SERVER_PIN_MISMATCH` で失敗する。`verifier` が `null` なら `ArgumentNullException` を、`productId` が空なら `ArgumentException` を投げる。
- `TryCreate` は、サーバーライセンスでないライセンスなら `ELM_WRONG_KIND`、鍵が P-256 の JWK でなければ `ELM_MALFORMED`、別の鍵なら `ELM_SERVER_PIN_MISMATCH` で失敗する。`license` が `null` なら `ArgumentNullException` を投げる。

| プロパティ | 型 | 説明 |
| --- | --- | --- |
| `License` | `VerifiedLicense` | サーバーライセンス。 |
| `KeyId` | `string` | サーバーの鍵の鍵 ID。ライセンスの `cnf.jkt` と同じ値だ。 |

## `ElasticLM.Client`

アクティベーションとリースのクライアント。`ElasticLM.Licensing` に依存し、受け取ったり保存したりするライセンスファイルとリースを、すべてそれで確かめる。インストール鍵を作って保存する。インストール鍵は、各リクエストに署名するデバイスの鍵ペアだ（[デバイスとプルーフ](../explanation/devices-and-proofs.md)で説明している）。

| 型 | 種類 | 説明 |
| --- | --- | --- |
| `ActivationClient` | クラス | SaaS 型のアクティベーションサービス `elm-service` のクライアント。[後述](#activationclient)。 |
| `ActivationClientOptions` | クラス | `ActivationClient` の設定。[後述](#activationclient)。 |
| `ActivationResult` | 抽象レコード | アクティベーション、トライアル、トークンの更新、またはインポートしたオフラインのレスポンスの結果。`Activated` の場合は、確かめて保存したライセンス（`License`）と、猶予期間内かどうか（`InGracePeriod`）を持つ。`Failed` の場合は `Error` と `RetryAfter` を持つ。 |
| `ActivationState` | 列挙型 | このインストールのアクティベーションの状態。`None`、`Active`、`RefreshFailing`、`Refused`、`CloneDetected` のいずれか。値は表の下で説明する。 |
| `ActivationStateChangedEventArgs` | クラス | `ActivationClient.StateChanged` のデータ。`Previous`、`Current`、`Error`（拒否や失敗で状態が変わったときはその理由、それ以外は `null`）。 |
| `InstallationClockGuard` | クラス | `FileClockGuard` と同じように状態をファイルに保存し、インストール鍵の自分用のコピーで署名する時刻巻き戻し対策。`InstallationKey.CreateClockGuard` が作る。破棄するとコピーを消す。 |
| `InstallationKey` | クラス | インストール鍵。[後述](#installationkey)。 |
| `InstallationKeyStore` | クラス | 製品のインストール鍵を作り、読む。[後述](#installationkeystore)。 |
| `KeyScope` | 列挙型 | インストール鍵を保存する場所。`User`（管理者権限は要らない）か `Machine`（サービスとして動くアプリ向け。書き込みには管理者権限が要る）。 |
| `Lease` | クラス | クライアントが持つリース。`Id`、`FeatureId`、`Seats`、`Token`（現在の `VerifiedLease`）、`IsBorrow`、`ExpiresAt`、`State`、`LastError`（表の下で説明する）。 |
| `LeaseResult` | 抽象レコード | リースの取得か借用の結果。`Acquired` の場合は `Lease` を、`Failed` の場合は `Error` と `RetryAfter` を持つ。 |
| `LeaseState` | 列挙型 | リースの状態。`Held`、`Retrying`、`Reclaiming`、`Lost`、`Released` のいずれか。値は表の下で説明する。 |
| `LeaseStateChangedEventArgs` | クラス | `LicenseClient.LeaseStateChanged` のデータ。`Lease`、`Previous`、`Current`、`Error`（`Retrying`、`Lost`、サーバーが確認しなかった返却のあとの `Released` のとき。それ以外は `null`）。サーバーが引き取らなかった借用は状態を保ち、イベントは発生しない。 |
| `LicenseClient` | クラス | オンプレミスのライセンスサーバーから、またはライセンスキーを使って `elm-service` から、シートのリースを受けるクライアント。[後述](#licenseclient)。 |
| `LicenseClientOptions` | クラス | `LicenseClient` の設定。[後述](#licenseclient)。 |
| `OfflineRequestResult` | 抽象レコード | オフラインのリクエストかアクティベーション解除のプルーフを作った結果。`Created` の場合は、ファイルのテキスト（`File`）と、待っていたリクエストを置き換えたかどうか（`Replaced`）を持つ。`Failed` の場合は `Error` を持つ。続きは表の下に書く。 |
| `ProofBuilder` | 静的クラス | `Create` は、1 つのリクエストにインストール鍵で署名するプルーフを作る。`HeaderName` は、それを運ぶヘッダーの名前（`ELM-Proof`）だ。自分でリクエストを送るアプリ向けで、クライアントは自分でプルーフを作る。 |

`ActivationState` の値:

- `None`: アクティベーションを保存していない。
- `Active`: アクティベーションを保存していて、このクライアントが始まってから、または最後にライセンスファイルを保存してから、トークンの更新に失敗も拒否もされておらず、サービスがクローンを報告していない。アクティベーション解除（成功した `DeactivateAsync` か、`CreateDeactivationProofAsync`）で終わり、状態は `None` に戻る。
- `RefreshFailing`: トークンの更新に失敗している。保存したファイルを期限まで使う。
- `Refused`: サービスがライセンスを拒否した。失効、一時停止、または期限切れ。
- `CloneDetected`: サービスがこのインストールの別のコピーを見つけた。自動のトークンの更新は止まる。

`Refused` と `CloneDetected` でも、保存したファイルは期限まで使う。`Check` はファイルの有効期限と猶予期間が終わるまで `Valid` を返し続けるので、どうするかはアプリが決める。どちらも最後の状態ではなく、次のことでまた変わる。

状態を決めるもの。別の状態に変わるたびに `ActivationClient.StateChanged` が発生する。

- `TryCreate` は、アクティベーションを保存していれば `Active`、していなければ `None` から始める。このときイベントは発生しない。
- `ActivateAsync`、`StartTrialAsync`、`ImportResponseAsync` で新しいライセンスファイルを保存すると、前の状態にかかわらず `Active` になる。保存したトライアルをアクティベーションで置き換えるときも、こうなる。
- トークンの更新のリクエストは、前の状態にかかわらず、その結果で状態を決める。自動のトークンの更新でも `RefreshAsync` でも同じで、下の図に示す。結果ごとの状態は次のとおり。
  - ライセンスファイルを保存した: `Active`。
  - `ELM_LICENSE_REVOKED`、`ELM_LICENSE_SUSPENDED`、`ELM_EXPIRED`: `Refused`。
  - `ELM_CLONE_DETECTED`: `CloneDetected`。自動のトークンの更新は止まる。
  - `ELM_ACTIVATION_NOT_FOUND`: 管理者がアクティベーションを消した。保存したファイルを消し、自動のトークンの更新は止まり、状態は `None` になる。
  - `ELM_PROOF_INVALID`: `RefreshFailing`。自動のトークンの更新は止まる。
  - それ以外の失敗: `RefreshFailing`。16 個のリクエストにレスポンスがなかったときに、`RefreshAsync` がリクエストを送らずに返す `ELM_INVALID_STATE` も、これに当たる。
- `RefreshAsync` がほかの理由でリクエストを送らずに `ELM_INVALID_STATE` を返したときは、状態は変わらない。その理由は、`ServiceUrl` がない、アクティベーションを保存していない、別のプロセスが 10 秒経ってもアクティベーションのロックを持っている、のどれかだ。
- アクティベーションを保存しているときに、アクティベーション解除やアクティベーションにサービスが `ELM_CLONE_DETECTED` を返したときも、`CloneDetected` になる。
- `DeactivateAsync` が成功したときと、`CreateDeactivationProofAsync` を呼んだときは、`None` になる。

トークンの更新が決める状態:

```mermaid
flowchart TD
    R["トークンの更新のリクエストが終わる"] --> Q{"その結果"}
    Q -->|"ライセンスファイルを保存した"| A["Active"]
    Q -->|"ELM_LICENSE_REVOKED、ELM_LICENSE_SUSPENDED、ELM_EXPIRED"| F["Refused"]
    Q -->|"ELM_CLONE_DETECTED"| C["CloneDetected"]
    Q -->|"ELM_ACTIVATION_NOT_FOUND"| N["None"]
    Q -->|"ELM_PROOF_INVALID かそれ以外の失敗"| RF["RefreshFailing"]
```

`Lease.LastError` は、最後に失敗したリースの更新かリースの再登録のエラー、またはサーバーが確認しなかった返却のエラーだ。サーバーが引き取らなかった借用は、前のエラーを保つ。

`LeaseState` の値:

- `Held`: 有効。借用でないリースは、期間の 3 分の 1 ごとに更新する。
- `Retrying`: 最後のリースの更新に失敗した。
- `Reclaiming`: サーバーが再起動したので、クライアントがリースを再登録している。
- `Lost`: どうするかはアプリが決める。次のときに `Lost` になる。
  - 借用でないリースが、リースの更新に成功する前に期限切れになった。
  - リースの再登録を拒否された。
  - `elm-service` がそのリースをもう知らなかった。
  - クローンを検出した。
- `Released`: アプリが返却した、または `DisposeAsync` が返却した。借用が返却済みになるのは、サーバーが引き取ったときか、サーバーがその借用を知らないときだけだ。

借用は期限切れで `Lost` になることはなく `Held` のままなので、`ExpiresAt` を現在時刻と比べる。状態とその変化は、[リースのライフサイクル](../explanation/floating-licenses.md#リースのライフサイクル)の図にある。

`OfflineRequestResult` の補足:

- `Replaced` が `true` なら、前のファイルを捨てるようユーザーに伝える。このファイルのあとで前のファイルを受け取ると、サービスはクローンと見なすからだ。
- アクティベーション解除のプルーフでは、`Replaced` は常に `false` になる。
- アクティベーションのリクエストにはライセンスキーが入るので、他人が読めない場所に置く。

### `InstallationKeyStore`

製品のインストール鍵を作り、読む。`ActivationClient` と `LicenseClient` は自分でこれを使う。アプリがこれを使うのは、鍵のサムプリントを表示するときや、`LicenseVerifier` に渡す `InstallationIdentity` を作るときだ。鍵があるのに読めないときは、鍵を置き換えない。新しい鍵にすると、アクティベーションを 1 つ余分に使うからだ。

| コンストラクター | 引数 |
| --- | --- |
| `InstallationKeyStore` | `string productId`、`KeyScope scope = KeyScope.User`、`string? directory = null`（`null` ならスコープの[既定のフォルダー](../explanation/devices-and-proofs.md#鍵の保存場所)） |

コンストラクターは、製品 ID が 1 から 64 文字の小文字、数字、`-` でない、またはスコープが定義されていない値なら `ArgumentException` を、製品 ID が `null` なら `ArgumentNullException` を投げる。

| メソッド | 引数 | 戻り値 | 動作 |
| --- | --- | --- | --- |
| `TryLoadOrCreate` | `out InstallationKey? key`、`out LicenseError? error` | `bool` | 鍵を読む。鍵のファイルがなければ、鍵とそのフォルダーを作る。鍵があるのに読めないとき、作れないとき、マシンスコープでほかのユーザーがフォルダーを読んだり置き換えたりできるとき（[鍵の保存場所](../explanation/devices-and-proofs.md#鍵の保存場所)を参照）は、`ELM_INSTALLATION_KEY_UNREADABLE` で失敗する。受け取った鍵は、使い終わったら破棄する。 |
| `TryLoad` | `out InstallationKey? key`、`out LicenseError? error` | `bool` | 鍵を読む。鍵がないか読めないときと、マシンスコープでほかのユーザーがフォルダーを読んだり置き換えたりできるときは、`ELM_INSTALLATION_KEY_UNREADABLE` で失敗する。受け取った鍵は、使い終わったら破棄する。 |
| `Delete` | なし | `void` | 鍵のファイルを消す。ファイルがなければ何もしない。 |

| プロパティ | 型 | 説明 |
| --- | --- | --- |
| `Directory` | `string` | 鍵を置くフォルダーのフルパス。 |
| `Scope` | `KeyScope` | スコープ。 |

### `InstallationKey`

`InstallationKeyStore` が読むか作るインストール鍵。公開のコンストラクターはない。使い終わったら破棄する。

| メンバー | 種類 | 引数 | 戻り値 | 説明 |
| --- | --- | --- | --- | --- |
| `Thumbprint` | プロパティ | なし | `string` | 鍵の JWK サムプリント。ライセンスとリースは、これに `cnf.jkt` として紐付く。 |
| `Identity` | メソッド | `IReadOnlyList<string> fingerprints` | `InstallationIdentity` | この鍵のサムプリントと、渡したフィンガープリントを持つ識別情報。フィンガープリントは通常 `MachineFingerprint.Compute` から得る。 |
| `CreateClockGuard` | メソッド | `string path` | `InstallationClockGuard` | ファイル `path` に状態を保存し、この鍵の自分用のコピーで署名する時刻巻き戻し対策。そのファイルのフォルダーは存在していなければならない。時刻巻き戻し対策を破棄すると、コピーを消す。`path` が空なら `ArgumentException` を、鍵が破棄済みなら `ObjectDisposedException` を投げる。 |
| `Dispose` | メソッド | なし | `void` | メモリ上の鍵を消す。鍵のファイルは残る。 |

### `ActivationClient`

ライセンスキーでこのインストールをアクティベーションするか、トライアルを始める。ライセンスファイルをインストール鍵の隣に保存し、アプリが動いているあいだトークンを更新し、アクティベーションを解除し、オフラインで確かめる。サービスに接続できないデバイスは、代わりにリクエストのファイルを作り、そのレスポンスをインポートする。流れは[アクティベーション](../explanation/activation.md)で説明している。

- 保存したアクティベーションファイルが壊れているときは、オフラインのメソッド（`CreateActivationRequestAsync` から `ForgetDeactivationProofAsync` まで）と `Check` は `ELM_MALFORMED` を返す。
- メソッドは複数のスレッドから呼んでよい。1 つのクライアントの呼び出しは 1 つずつ実行し、1 台のデバイスのリクエストは、プロセスをまたいで 1 つずつ送る。
- サービスの TLS 証明書は OS が確かめる。
- 公開のコンストラクターはない。クライアントは `TryCreate` で作り、`DisposeAsync` で破棄する。

[SaaS 型のアクティベーションサービスを動かして .NET のアプリをオンラインでアクティベーションする](../tutorials/activate-an-app-online.md)では、`TryCreate` を呼び、次に `StartTrialAsync` か `ActivateAsync` を呼び、最後に `Check` を呼ぶアプリを作る。

| メソッド | 引数 | 戻り値 | 動作 |
| --- | --- | --- | --- |
| `TryCreate` | `ActivationClientOptions options`、`out ActivationClient? client`、`out LicenseError? error` | `bool` | インストール鍵があれば読み、マシンフィンガープリントを計算し、保存したアクティベーションを読んで、そのトークンの更新を予定する。サービスには接続しない。続きは表の下に書く。 |
| `ActivateAsync` | `string licenseKey`、`CancellationToken cancellationToken = default` | `Task<ActivationResult>` | ライセンスキーでこのインストールをアクティベーションする。続きは表の下に書く。 |
| `StartTrialAsync` | `CancellationToken cancellationToken = default` | `Task<ActivationResult>` | 製品のトライアルを始める。続きは表の下に書く。 |
| `RefreshAsync` | `CancellationToken cancellationToken = default` | `Task<ActivationResult>` | 保存したアクティベーションのトークンを、まだ時期が来ていなくても今すぐ更新する。クライアントは、トークンの更新を始める期間に入ったときにも自分で更新する。続きは表の下に書く。 |
| `DeactivateAsync` | `CancellationToken cancellationToken = default` | `Task<LicenseError?>` | このインストールのアクティベーションを解除する。サービスがその枠を解放し、保存したライセンスファイルを消す。続きは表の下に書く。 |
| `CreateActivationRequestAsync` | `string licenseKey`、`bool renew = false`、`CancellationToken cancellationToken = default` | `Task<OfflineRequestResult>` | オフラインのアクティベーションのリクエスト（`.elmreq`）を作る。続きは表の下に書く。 |
| `CreateRefreshRequestAsync` | `bool renew = false`、`CancellationToken cancellationToken = default` | `Task<OfflineRequestResult>` | 保存したアクティベーションの、オフラインでのトークンの更新のリクエストを作る。期限が切れるか、そのレスポンスをインポートするまでは、同じリクエストを返す。アクティベーションがなければ `ELM_INVALID_STATE` を返す。 |
| `ImportResponseAsync` | `string response`、`CancellationToken cancellationToken = default` | `Task<ActivationResult>` | 待っているリクエストへのサービスのレスポンス（`.elmresp`、最大 256 KiB）をインポートし、オンラインのレスポンスと同じように確かめて保存する。続きは表の下に書く。 |
| `CreateDeactivationProofAsync` | `CancellationToken cancellationToken = default` | `Task<OfflineRequestResult>` | オフラインのアクティベーション解除のプルーフ（`.elmdeact`）を作り、保存したアクティベーションを消す。続きは表の下に書く。 |
| `ForgetDeactivationProofAsync` | `CancellationToken cancellationToken = default` | `Task<LicenseError?>` | ユーザーがサービスにプルーフを渡したあとで、保存したアクティベーション解除のプルーフを忘れ、インストールがもう一度アクティベーションできるようにする。プルーフがなければ何もしない。 |
| `Check` | `string? featureId`、`string? version`、`LicenseKind kind = LicenseKind.Standard` | `LicenseVerificationResult` | 保存したライセンスファイルを、このインストールの鍵と現在のマシンフィンガープリントに照らしてオフラインで確かめる。続きは表の下に書く。 |
| `DisposeAsync` | なし | `ValueTask` | トークンの更新のタイマーを止め、始まっているトークンの更新をキャンセルして、それを最大 5 秒待つ。アクティベーションは残る。`StateChanged` のハンドラーから呼んでもよい。 |

メソッドの補足:

- `TryCreate`:
  - マシンスコープでは、まず、すでにあるフォルダーを確かめる（[鍵の保存場所](../explanation/devices-and-proofs.md#鍵の保存場所)）。
  - インストール鍵がなければ、最初の `ActivateAsync`、`StartTrialAsync`、`CreateActivationRequestAsync` が作る。
  - `ELM_INSTALLATION_KEY_UNREADABLE` で失敗する。マシンスコープのフォルダーが確認を通らなければ、鍵がまだなくても失敗する。
  - 製品 ID が正しくない、サービスの URL が https でもループバックアドレスへの http でもない、アプリのバージョンが 64 バイトを超える、のどれかなら `ArgumentException` を投げる。
  - `Trust` か `TimeProvider` が `null` なら `ArgumentNullException` を投げる。
- `ActivateAsync`:
  - 保存したトライアルは、成功すれば置き換える。
  - それ以外のアクティベーションか、アクティベーション解除のプルーフを保存しているときは、リクエストを送らずに `ELM_INVALID_STATE` を返す。先にアクティベーションを解除する。
  - キャンセルしたリクエストは `ELM_NETWORK_ERROR` で終わる。
  - レスポンスのライセンスファイルが別のリクエストに応えたものなら、`ELM_REQUEST_MISMATCH` で失敗し、保存したものを何も変えない。
- `StartTrialAsync`:
  - トライアルを含めて何かのアクティベーションを保存しているとき、またはアクティベーション解除のプルーフを保存しているときは、リクエストを送らずに `ELM_INVALID_STATE` を返す。
  - レスポンスのライセンスファイルが別のリクエストに応えたものなら、`ELM_REQUEST_MISMATCH` で失敗する。
- `RefreshAsync`:
  - `ServiceUrl` がない、アクティベーションを保存していない、またはこのデバイスの別のプロセスが 10 秒経ってもアクティベーションのロックを持っているときは、リクエストを送らずに `ELM_INVALID_STATE` を返す。状態は変わらない。
  - 16 個のリクエストにレスポンスがなかった（待っているオフラインのリクエストは 1 つと数える）ときも、リクエストを送らずに `ELM_INVALID_STATE` を返す。状態は `RefreshFailing` になる。
  - レスポンスのライセンスファイルが、別のアクティベーションのものか、保持している値より大きいシーケンス番号を持たないか、別のリクエストに応えたものなら、`ELM_REQUEST_MISMATCH` で失敗する。保存したアクティベーションは残り、状態は `RefreshFailing` になる。
- `DeactivateAsync`:
  - インストール鍵は残る。
  - サービスがもう持っていないアクティベーションは、解除したものとして扱う。
  - 失敗したときは何も消さない。
- `CreateActivationRequestAsync`:
  - 7 日後に期限が切れるか、そのレスポンスをインポートするまでは、同じリクエストを署名し直して返す。
  - `renew` を指定すると、それより前でも新しいリクエストを作る。デバイスの時計が遅れていて、サービスが `ELM_REQUEST_EXPIRED` を返したときに使う。
  - トライアル以外のアクティベーションか、アクティベーション解除のプルーフを保存しているときは `ELM_INVALID_STATE` を返す。
- `ImportResponseAsync`:
  - 別のリクエストへのレスポンスか、`activationId` がトークンの値と違うレスポンスなら `ELM_REQUEST_MISMATCH` で失敗する。
  - レスポンスでないテキストなら `ELM_MALFORMED` で失敗する。
  - 保存したレスポンスをもう一度インポートしても、何も変わらない。
- `CreateDeactivationProofAsync`:
  - インストール鍵は残る。
  - プルーフは保存し、`ForgetDeactivationProofAsync` を呼ぶまで同じものを返す。それまでは、アクティベーションもトライアルも拒否する。
  - アクティベーションがなければ `ELM_INVALID_STATE` を返す。
- `Check`:
  - 呼び出すたびにファイルを読み、サービスには接続しない。
  - アクティベーションを保存していなければ `ELM_LICENSE_NOT_FOUND`、保存したファイルが壊れていれば `ELM_MALFORMED` で失敗する。
  - `State` は見ない。`Refused` と `CloneDetected` でも、保存したファイルが検証に通るあいだは `Valid` を返す。

| プロパティまたはイベント | 型 | 説明 |
| --- | --- | --- |
| `State` | `ActivationState` | アクティベーションの状態。 |
| `ActivationId` | `string?` | 保存したアクティベーションの ID、または `null`。 |
| `StateChanged` | `EventHandler<ActivationStateChangedEventArgs>` | 状態が変わったときに発生する。アクティベーション、アクティベーション解除、トークンの更新の失敗と回復、拒否、クローンの検出、管理者が消したアクティベーションのときだ。クライアントのロックの外で発生し、ハンドラーの例外は無視する。`DisposeAsync` のあとには発生しない。 |

設定は `ActivationClientOptions` で指定する（どのプロパティにも `init` アクセサーがあるので、オブジェクトを作るときにだけ設定できる）。

| プロパティ | 型 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `ProductId` | `string` | なし | はい | 製品の `code`。1 から 64 文字の小文字、数字、`-`。インストール鍵のフォルダーの名前にもなる。 |
| `ServiceUrl` | `Uri?` | `null` | いいえ | `elm-service` の URL。https か、ループバックアドレスへの http。表の下を参照。 |
| `Trust` | `TrustStore` | なし | はい | ベンダーのルート鍵。ライセンスファイルはこれに照らして確かめる。 |
| `KeyScope` | `KeyScope` | `KeyScope.User` | いいえ | インストール鍵とアクティベーションを保存する場所。 |
| `DataDirectory` | `string?` | `null` | いいえ | インストール鍵とアクティベーションを置くフォルダー。`null` ならスコープの既定のフォルダー（[鍵の保存場所](../explanation/devices-and-proofs.md#鍵の保存場所)）。 |
| `SendClientInfo` | `bool` | `false` | いいえ | ホスト名と OS のユーザー名を送るかどうか。サービスがこれを保存するのは、ポリシーの `clientInfoStrategy` が `hostAndUser` のときだけだ。 |
| `AppVersion` | `string?` | `null` | いいえ | 監査ログのために送るアプリのバージョン。UTF-8 で最大 64 バイトで、制御文字を含まない。表の下を参照。 |
| `ClockGuard` | `IClockGuard?` | `null` | いいえ | 時刻巻き戻し対策。`null` なら、インストール鍵のフォルダーにあるファイル `clock` を使い、インストール鍵で署名する `FileClockGuard` になる。 |
| `VerifierOptions` | `LicenseVerifierOptions?` | `null` | いいえ | 検証側のオプション。`null` なら既定値。 |
| `TimeProvider` | `TimeProvider` | `TimeProvider.System` | いいえ | 時計。リクエストにかけられる 30 秒と、Windows で `activation.json` を置き換えるときの待ち時間も、この時計で数える。表の下を参照。 |

`ServiceUrl`:

- ループバックアドレスへの http は、テストと手元で試すためのものだ。本番では https を使う。
- `null` は、サービスに一度もつながらず、オフラインのファイルだけを使うデバイス向けだ。このときオンラインの操作は `ELM_INVALID_STATE` を返し、自動ではトークンを更新しない。

`AppVersion`:

- 含んではいけない制御文字は、U+0000 から U+001F、U+007F、U+0080 から U+009F だ。
- ライブラリは長さだけを確かめる。制御文字を含むバージョンのリクエストは、サービスが `ELM_MALFORMED` で断る。

`TimeProvider` が時刻のほかに数えるもの:

- リクエストにかけられる 30 秒。テストで偽の時計を使うと、止まったリクエストは時計を進めるまで終わらない。リクエストの途中で時計を 30 秒より多く進めると、そのリクエストは `ELM_NETWORK_ERROR` で終わる。
- Windows では、`activation.json` を置き換えられないときの待ち時間。たとえば、ほかのクライアントやプログラムがそのファイルを開いているときだ。
  1. 待ちは、置き換えが断られたときにだけ始まる。
  2. クライアントは、この時計で 100 ミリ秒ごとに、最長 2 秒まで置き換えをやり直す。待つあいだは、呼び出しを実行しているスレッドが止まる（await で待つのではない）。
  3. 2 秒を過ぎても置き換えられなければ、ファイルを書けないときと同じく失敗する（`ELM_INTERNAL_ERROR`）。

  テストで偽の時計を進めなければ、この待ちは終わらない。別のスレッドから時計を進めるか、呼び出しのあいだはクライアントのファイルを開いたままにしない。

### `LicenseClient`

オンプレミスのライセンスサーバーからシートのリースを受ける。サーバーのライセンスをベンダーのトラストストアとピンに照らして確かめ、リースを取得し、それぞれをその期間の 3 分の 1 ごとに更新し、サーバーが再起動したあとはリースを再登録し、最後に返却する。リース、リースの更新、リースの再登録、借用は[フローティングライセンス](../explanation/floating-licenses.md)で説明している。

`LicenseKey` を設定すると、代わりに `elm-service` からリースを受ける。

- TLS は OS の信頼で確かめる。
- 各リースは、それと一緒に届く鍵証明書で確かめる。
- サービスが知らないリースは、再登録せずに失われる。

メソッドは複数のスレッドから呼んでよい。サーバーへのリクエストは 1 つずつ送る。公開のコンストラクターはない。クライアントは `TryCreate` で作り、`DisposeAsync` で破棄する。

[ライセンスサーバーを動かして .NET のアプリでフローティングライセンスのリースを受ける](../tutorials/use-a-floating-license.md)では、`TryCreate`、`AcquireLeaseAsync`、`ReleaseLeaseAsync`、`BorrowLeaseAsync` をこの順に呼ぶアプリを作る。

| メソッド | 引数 | 戻り値 | 動作 |
| --- | --- | --- | --- |
| `TryCreate` | `LicenseClientOptions options`、`out LicenseClient? client`、`out LicenseError? error` | `bool` | インストール鍵を読み、なければ作って、マシンフィンガープリントを計算する。サーバーには接続しない。`ELM_INSTALLATION_KEY_UNREADABLE` で失敗する。投げる例外は表の下に書く。 |
| `AcquireLeaseAsync` | `string featureId`、`string? version = null`、`int count = 1`、`CancellationToken cancellationToken = default` | `Task<LeaseResult>` | `count` 個のシートのリースを取得し、その更新を始める。続きは表の下に書く。 |
| `BorrowLeaseAsync` | `string featureId`、`TimeSpan period`、`string? version = null`、`int count = 1`、`CancellationToken cancellationToken = default` | `Task<LeaseResult>` | 1 秒以上の期間でリースを借用する。続きは表の下に書く。 |
| `GetBorrowedLeases` | なし | `IReadOnlyList<Lease>` | このクライアントのサーバーの URL とモードについて保存した借用（最大 1,000 ファイル）を読み、借用したときと同じようにそれぞれを検証する。続きは表の下に書く。 |
| `ReleaseLeaseAsync` | `Lease lease`、`CancellationToken cancellationToken = default` | `Task<LicenseError?>` | リースを返却し、その更新を止める。別のクライアントのリースなら `ArgumentException` を投げる。続きは表の下に書く。 |
| `ResetServerPin` | `Uri serverUrl` | `bool` | サーバーのピンを消す。次のリクエストでは、最初に接続したときと同じようにサーバーを確かめる。続きは表の下に書く。 |
| `DisposeAsync` | なし | `ValueTask` | リースの更新のタイマーを止め、借用でないリースを返却し、鍵と接続を解放する。借用は返却しない。続きは表の下に書く。 |

メソッドの補足:

- `TryCreate` は、オプション、`ServerUrl`、`Trust`、`TimeProvider` のどれかが `null` なら `ArgumentNullException` を投げる。
- `TryCreate` は、次のどれかなら `ArgumentException` を投げる。
  - 製品 ID が正しくない。
  - サーバーの URL が https の絶対 URL でない（ライセンスキーがあれば、ループバックアドレスへの http も許す）。
  - ライセンスキーが空か、`ExpectedServerLicenseId` と一緒に指定した。
  - アプリのバージョンが 64 バイトを超える。
- `AcquireLeaseAsync`:
  - オンプレミスのサーバーからの場合、最初の呼び出しでサーバーライセンスとサーバーの鍵を取得して確かめる。
  - キャンセルしたリクエストは `ELM_NETWORK_ERROR` で終わる。
  - `count` が 1 より小さければ `ArgumentOutOfRangeException` を投げる。
- `BorrowLeaseAsync`:
  - サーバーが許すより長い期間は、サーバーが拒否する。サーバーは、借用がライセンスか機能の終わりを過ぎないように、期間を短くすることがある。
  - 借用は更新せず、期限が切れるまで有効で、検証に必要なものと一緒にインストール鍵の隣に保存する。
- `AcquireLeaseAsync` と `BorrowLeaseAsync` は、どちらも次のときに失敗する。
  - レスポンスのリースがこのリクエストに対するものでなければ、`ELM_REQUEST_MISMATCH` で失敗する。クライアントはそのレスポンスのリースを保持も返却もしない。
  - オンプレミスのサーバーからの場合、`version` が、サーバーライセンスでその機能に決められたバージョンの範囲（`ver`）の外にあれば、サーバーがリースを発行していても `ELM_FEATURE_VERSION_NOT_LICENSED` で失敗する。クライアントはそのリースの返却をサーバーに頼む。
- `AcquireLeaseAsync` か `BorrowLeaseAsync` のレスポンスが届かなかったか、受け取らなかったときは、クライアントは、呼び出しが戻る前に、サーバーがこのリクエストに発行したリースがあればその返却を頼む（[レスポンスが届かなかったとき](../explanation/floating-licenses.md#レスポンスが届かなかったとき)を参照）。
  - 接続を受け付けたまま応えないサーバーでは、呼び出しの各リクエストがレスポンスを 30 秒待つ。同じクライアントのほかの操作（自動のリースの更新など）を待つ時間を除いて、呼び出しには 30 秒ほどから 90 秒ほどかかる。
    - 60 秒ほど: 取得か借用のリクエストと、そのあとの返却。
    - 90 秒ほど: 以前の呼び出しから返却が残っているとき。呼び出しは、取得か借用の前にその返却を送る。
    - 30 秒ほど: クライアントが、サーバーライセンス（オンプレミスの場合）かサーバーのノンスをまだ持っていないとき。最初の呼び出しがこれにあたる。それを取りにいくリクエストにレスポンスがなく、呼び出しは、取得も借用も返却も送らない。
  - デバイスから出なかったリクエストには返却を送らないので、接続を拒否された呼び出しはすぐに戻る。
- `GetBorrowedLeases`:
  - リクエストは送らないので、リクエストとの比較はしない。
  - 期限が切れた借用は削除する。
  - 検証に通らないファイルはそのまま残し、返さない。
  - このクライアントが返却した借用は、ファイルを削除できなかったときも結果に入れない。保存した借用を読む前に、その削除をやり直す（`ReleaseLeaseAsync` を参照）。
- `ReleaseLeaseAsync` の、リースごとの扱い:
  - 借用でないリースは、サーバーに届かなかったときでも、そのあと `Released` になる。サーバーは期限が来たときにそのリースを捨てる。
  - サーバーが `ELM_UNKNOWN_LEASE` 以外のコードで拒否したか、サーバーに届かなかった借用は、状態、ファイル、前の `LastError` を保ち、イベントを発生させない。
  - すでに失われたリースや返却したリースは送り直さず、呼び出しは `null` を返す。
- `ReleaseLeaseAsync` で、返却した借用のファイルを削除できないとき（たとえば、ほかのプログラムが削除を許さずにファイルを開いているときや、アクセス許可で削除が禁じられているとき）:
  - 呼び出しはそれでも `null` を返し、リースは `Released` になる。
  - このクライアントはリース ID をメモリに保持し、そのファイルを `GetBorrowedLeases` の結果に入れない。
  - そのあと、`GetBorrowedLeases` を呼ぶたびと、`BorrowLeaseAsync` が借用を保存する前に毎回、削除が通るまでやり直す。
  - サーバーはそのシートをすでに引き取っているが、同じインストール鍵のフォルダーを使うほかのクライアントと、再起動したあとのこのクライアントは、そのファイルを、期限が切れるまで有効な借用として `GetBorrowedLeases` で返す。
- `ResetServerPin`:
  - 意図して別のマシンに移したサーバーのためのものだ。
  - 前のサーバーライセンスのファイルに戻ったサーバーから、またリースを受けるためにも使う（[新しいファイルでは取り上げられないもの](../how-to/renew-a-server-license.md#新しいファイルでは取り上げられないもの)を参照）。
  - ピンがなかったとき、ファイルを消せないとき、そしてライセンスキーのあるクライアントでは常に、`false` を返す。
- `DisposeAsync`:
  - リースの更新のタイマーを止める。
  - レスポンスが届かなかったか受け取らなかった取得と借用について、まだ送れていない返却を送る。
  - 借用でないリースを返却する。5 秒で諦め、失敗は無視する。返却されなかったリースは、サーバーが期限に捨てる。
  - 鍵と接続を解放する。
  - 借用は返却しない。借用は有効なまま、ディスクに残る。

| プロパティまたはイベント | 型 | 説明 |
| --- | --- | --- |
| `InstallationKeyThumbprint` | `string` | このインストールの鍵のサムプリント。リースはこれに紐付く。 |
| `LeaseStateChanged` | `EventHandler<LeaseStateChangedEventArgs>` | リースの状態が変わったときに発生する。リースの更新の失敗と回復、リースの再登録、リースの喪失、返却のときだ。続きは表の下に書く。 |

`LeaseStateChanged` の補足:

- クライアントのロックの外で発生するので、ハンドラーから `ReleaseLeaseAsync` を呼んでよい。
- リースの更新による変化はタイマーのスレッドで発生し、そこでのハンドラーの例外は無視する。
- `ReleaseLeaseAsync` の呼び出しによる変化は、呼び出したスレッドで、呼び出しが戻る前に発生し、ハンドラーの例外はその呼び出しから出てくる。
- `DisposeAsync` は、返却するリースについてイベントを発生させない。

設定は `LicenseClientOptions` で指定する（どのプロパティにも `init` アクセサーがあるので、オブジェクトを作るときにだけ設定できる。`TryCreate` はそのコピーを取る）。

| プロパティ | 型 | 既定 | 必須 | 意味 |
| --- | --- | --- | --- | --- |
| `ProductId` | `string` | なし | はい | アプリの製品 ID。1 から 64 文字の小文字、数字、`-`。 |
| `ServerUrl` | `Uri` | なし | はい | オンプレミスのライセンスサーバーの URL。https でなければならない（たとえば `https://licenses.example:7070/`）。`LicenseKey` があるときは、`elm-service` の URL。表の下を参照。 |
| `LicenseKey` | `string?` | `null` | いいえ | `elm-service` からリースを受けるためのライセンスキー。オンプレミスのサーバーなら `null`。キーがあるとき、クライアントはサーバーのピンを保存しない。キーはメモリにだけ持ち、リースを取得するときにだけ送る。 |
| `Trust` | `TrustStore` | なし | はい | ベンダーのトラストストア。サーバーライセンスを、`LicenseKey` があるときはサービスのリースの鍵証明書を、これで検証する。 |
| `ExpectedServerLicenseId` | `string?` | `null` | いいえ | サーバーが持っていなければならないサーバーライセンスの ID。`null` なら最初に見たものを受け入れ、以降はそれを求める。ID を指定すると、別のマシンに移したサーバーも、同じ ID なら受け入れる。`LicenseKey` と一緒には指定できない。 |
| `KeyScope` | `KeyScope` | `KeyScope.User` | いいえ | インストール鍵とサーバーのピンを保存する場所。 |
| `DataDirectory` | `string?` | `null` | いいえ | インストール鍵とピンを置くフォルダー。`null` ならスコープの既定のフォルダー（[鍵の保存場所](../explanation/devices-and-proofs.md#鍵の保存場所)）。 |
| `SendClientInfo` | `bool` | `false` | いいえ | 新しいリースごとに、ホスト名と OS のユーザー名を送るかどうか。オンプレミスでは、サーバーの[アクセスルール](server-configuration.md#アクセスルール)の `host:` と `user:` のエントリーがこれを使う。クライアントが自分で名乗る値なので、サーバーは確かめられない。 |
| `AppVersion` | `string?` | `null` | いいえ | 新しいリースごとに送るアプリのバージョン。UTF-8 で最大 64 バイトで、制御文字を含まない。表の下を参照。 |
| `ClockGuard` | `IClockGuard?` | `null` | いいえ | サーバーライセンスとリースのための時刻巻き戻し対策。`null` なら、インストール鍵のフォルダーにあるファイル `clock` を使い、インストール鍵で署名する `FileClockGuard` になる。 |
| `VerifierOptions` | `LicenseVerifierOptions?` | `null` | いいえ | 検証側のオプション（時刻のずれ）。`null` なら既定値。 |
| `TimeProvider` | `TimeProvider` | `TimeProvider.System` | いいえ | 時計。リクエストにかけられる 30 秒と、Windows でサーバーのピンのファイルを置き換えるときの待ち時間も、この時計で数える。表の下を参照。 |

`LicenseKey` があるときの `ServerUrl`: https か、テストと手元で試すためにループバックアドレスへの http。本番では https を使う。

`AppVersion`:

- 含んではいけない制御文字は、U+0000 から U+001F、U+007F、U+0080 から U+009F だ。
- ライブラリは長さだけを確かめる。制御文字を含むバージョンのリースのリクエストは、どちらのサーバーも `ELM_MALFORMED` で断る。

`TimeProvider` が時刻のほかに数えるもの:

- リクエストにかけられる 30 秒。テストで偽の時計を使うと、止まったリクエストは時計を進めるまで終わらない。リクエストの途中で時計を 30 秒より多く進めると、そのリクエストは `ELM_NETWORK_ERROR` で終わる。
- Windows では、サーバーのピンのファイル（`servers/` にある）を置き換えられないときの待ち時間。たとえば、ほかのクライアントやプログラムがそのファイルを開いているときだ。
  1. 待ちは、置き換えが断られたときにだけ始まる。
  2. クライアントは、この時計で 100 ミリ秒ごとに、最長 2 秒まで置き換えをやり直す。待つあいだは、呼び出しを実行しているスレッドが止まる（await で待つのではない）。
  3. 2 秒を過ぎても置き換えられなければ、ファイルを書けないときと同じく失敗する（`ELM_INTERNAL_ERROR`）。

  テストで偽の時計を進めなければ、この待ちは終わらない。別のスレッドから時計を進めるか、呼び出しのあいだはクライアントのファイルを開いたままにしない。
