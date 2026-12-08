# Trials Overlay sunucusu

Vercel Functions (Node 22, TypeScript) + Neon Postgres. Discord ile giriş, topluluk kodları, oylar, güncelleme indirme, katkı kaydı.
Erişim, sahibin yönettiği bir izin listesiyle verilir (Discord'da `/izin` komutları).
Ücretsiz katmanlarda çalışır. Bu klasör Vercel projesinin Root Directory'sidir.

## Ortam değişkenleri (Vercel > Settings > Environment Variables)

| Ad | Değer |
|---|---|
| `DATABASE_URL` | Neon bağlantı adresi (Neon'u Vercel'e eklediğinde otomatik gelir; adı farklıysa bu adla kopyala) |
| `DISCORD_CLIENT_ID` | Discord uygulamasının Application ID (OAuth2 sayfasındaki Client ID) |
| `DISCORD_CLIENT_SECRET` | OAuth2 sayfasındaki Client Secret |
| `DISCORD_BOT_TOKEN` | Bot sayfasındaki token |
| `DISCORD_PUBLIC_KEY` | General Information sayfasındaki Public Key (gizli değil) |
| `DISCORD_LOG_CHANNEL_ID` | `#log` kanalının ID'si |
| `DISCORD_CONTRIB_CHANNEL_ID` | `#katkılar` kanalının ID'si |
| `GITHUB_TOKEN` | Salt-okunur GitHub token (aşağıda) |
| `GITHUB_REPO` | `kadrxy/trials-overlay` |
| `PUBLIC_BASE_URL` | `https://<proje>.vercel.app` (sonda `/` olmadan) |
| `TOKEN_PEPPER` | Uzun rastgele bir metin (en az 32 karakter; örn. PowerShell: `[Convert]::ToBase64String((1..48 \| % { Get-Random -Max 256 }))`) |

Bunları repoya yazma, kimseyle paylaşma. `TOKEN_PEPPER` sonradan değişirse herkes yeniden giriş yapmak zorunda kalır.

## 1. Discord Developer Portal

1. https://discord.com/developers/applications > **New Application** (ad: Trials Overlay).
2. **OAuth2** sayfası: **Client ID** ve **Client Secret** (Reset Secret ile görünür) değerlerini not et.
   **Redirects** bölümüne `<PUBLIC_BASE_URL>/api/login/callback` ekle ve kaydet (örn. `https://trials-overlay.vercel.app/api/login/callback`).
   Adres Vercel'de proje adı belli olduktan sonra kesinleşir; gerekirse sonra dön ve ekle.
3. **Bot** sayfası: **Reset Token** ile bot token'ı al. Privileged Gateway Intents açmana gerek yok (gateway kullanılmıyor).
4. Botu sunucuya ekle: **OAuth2 > URL Generator**: Scopes `bot`; Bot Permissions **View Channels** ve **Send Messages**. Çıkan adresi tarayıcıda aç, sunucunu seç.
5. Discord'da **Ayarlar > Gelişmiş > Geliştirici Modu**'nu aç. Sonra sağ tıkla "ID'yi Kopyala":
   - `#log` kanalı: `DISCORD_LOG_CHANNEL_ID`; `#katkılar` kanalı: `DISCORD_CONTRIB_CHANNEL_ID`
6. Botun rolünün `#log` ve `#katkılar` kanallarını görüp mesaj yazabildiğinden emin ol. Bot sunucuda yalnızca bu iki kanala yazmak için durur.
7. `#katkılar` ve `#log` kanallarını yalnızca izinli kişiler (ve yöneticiler) görebilmeli: `#katkılar` her yeni kodu açık yazar; herkese açık bir kanal kodları izni olmayanlara da verir.
8. Sunucu deploy edildikten sonra, bu sırayla (Discord, adresi kaydederken imzalı bir PING gönderir; anahtar yoksa adres kaydedilmez):
   1. **General Information** sayfasındaki **Public Key**'i Vercel'e `DISCORD_PUBLIC_KEY` olarak ekle ve redeploy et.
   2. **Installation** sayfasında **User Install**'ı aç (kapsam `applications.commands`).
   3. **General Information** sayfasında **Interactions Endpoint URL** olarak `<PUBLIC_BASE_URL>/api/interactions` gir ve kaydet.
   4. User install bağlantısını bir kez açıp uygulamayı kendi hesabına ekle.
   5. `<PUBLIC_BASE_URL>/api/health` adresini aç: komutları kaydeder (`"commands": "ok"`).
   6. İlk 1.3.0 deploy'undan hemen sonra `/izin liste` çalıştır ve listede olmaması gereken herkesi `/izin al` ile çıkar (tek seferlik
      doldurma, aktif cihazı olan herkesi kopyalar; rolü daha önce alınmış biri de buna dahil).

## İzin listesi

Uygulamanın sahibi her zaman izinlidir. Liste ilk açılışta, o an aktif cihazı olan herkesle bir kez doldurulur. İlk 1.3.0 deploy'undan
hemen sonra `/izin liste` çalıştır ve olmaması gereken herkesi `/izin al` ile çıkar (doldurma her aktif cihazı kopyalar). Sonrası sahibin
elinde (yalnızca sahip kullanabilir, cevaplar sadece sana görünür):

- `/izin ver kişi:<kullanıcı> [link:<profil>]`, `/izin al kişi:<kullanıcı>`, `/izin liste`, `/izin profil kişi:<kullanıcı> link:<profil>`
  (profil bağlantısı için aşağıdaki "Outlast profili")
- bir kullanıcıya sağ tık > Uygulamalar > **İzin ver** / **İzni al**
- izni olmayan biri giriş denerse `#log`'a düşen mesajdaki **İzin ver** düğmesi

İzni alınan kişinin uygulaması bir sonraki oturum kontrolünde kilitlenir. Her değişiklik `#log`'a yazılır. Discord kısa bir süre
erişilemezse sahip de "izin yok" alabilir; buna karşı bir kez `/izin ver kişi:<kendin>` çalıştır (sahibi de listeye yazar).

## Outlast profili

Kod ekleyenler ve Emeği geçenler'deki geliştirici satırı, kişinin outlasttrialsstats.com profilindeki oyun içi adı, avatarı, prestige
ve seviyesiyle görünür (profil yoksa Discord adı). Sunucu bunu profil sayfasının herkese açık bağlantı önizlemesinden (`og:` etiketleri)
okur: en fazla 24 saatte bir, 5 sn sınırla, oturum cevabından sonra. Aynı sayfa okunamazsa eski bilgi kalır; sayfa değişince eski
kart silinir (yeni sayfa okunamazsa Discord adı görünür).

- Uygulama oyunun logundaki kendi profil kimliğini oturum kontrolüyle gönderir; sunucu bunu
  `outlasttrialsstats.com/profile/<kimlik>` sayfası olarak kaydeder. Uygulamadan gelen sayfa değişikliği en fazla 10 dakikada bir
  uygulanır.
- Sahip bir kişinin sayfasını elle verebilir, bu uygulamanın gönderdiğinin önüne geçer:
  `/izin ver kişi:<kullanıcı> link:<bağlantı>` ya da yalnızca profil için `/izin profil kişi:<kullanıcı> link:<bağlantı>`.
  Bağlantı `https://outlasttrialsstats.com/@<ad>` ya da `https://outlasttrialsstats.com/profile/<kimlik>` olmalı (sondaki `/`
  olabilir; `?` veya `#` içeremez). Önizleme hemen okunur.
- Geliştirici kartı sahibin kendi kaydından gelir: uygulamada giriş yapıp oyunu açman yeter. İstersen
  `/izin profil kişi:<kendin> link:<bağlantın>` ile sabitle (hiç giriş yapmadıysan kart bununla da oluşur).

## 2. GitHub token

GitHub > Settings > Developer settings > Fine-grained personal access tokens > **Generate new token**:
Repository access: **Only select repositories** > `trials-overlay`; Permissions: **Contents: Read-only** (başka izin yok).
Süre dolunca yenilemeyi unutma. Değeri `GITHUB_TOKEN` olarak gir. Sürümler `vX.Y.Z` etiketli release olmalı ve `TrialsOverlay.zip` dosyasını içermeli.

## 3. Vercel

1. https://vercel.com > **Add New > Project** > GitHub reposu `kadrxy/trials-overlay`'i içe aktar.
2. **Root Directory**: `server`. Framework Preset: Other.
3. **Storage** (veya Marketplace) sekmesinden **Neon** ekle, projeye bağla (`DATABASE_URL` eklenir).
4. Yukarıdaki ortam değişkenlerini gir (hepsi Production için).
5. **Deploy** (değişken ekledikten sonra gerekirse **Redeploy**). Projenin adresi `PUBLIC_BASE_URL` olur; Discord redirect'i bu adresle eşleşmeli.
6. Tablolar ilk istekte kendiliğinden oluşur (`CREATE TABLE IF NOT EXISTS`).
7. 1.3.0'ı yayınlarken: önce production'a deploy et ve ilk olarak production adresindeki `/api/health`'i aç. Production veritabanını
   kullanan bir preview deploy'unu bundan önce açma: preview'lar (`VERCEL_ENV=preview`) izin listesi doldurmasını atlar, ama Vercel'in
   sistem ortam değişkenleri kapalıysa bu ayrım yapılamaz.

## Yerel kontrol

```
pnpm install
pnpm test
pnpm exec tsc --noEmit
```

Testler ağ veya veritabanı kullanmaz.

## Topluluk kodları

`data/community.json` temel listedir; kabul edilen katkılar üstüne eklenir (dosya, çakışmada kazanır). Dosyayı güncelleyip deploy edersen herkes bir sonraki oturumda yeni sürümü senkronlar.

`GET /api/codes`: kodu çağıranın kendi `added` katkısından gelen kayıtta `"own": true` olur (`mine`'dan sonra; diğer kayıtlarda alan yoktur), `version` buna göre değişir.

Oy kuralı: kendi katkısı olan koda oy verilemez (`POST /api/contribute` `vote` 404 `{ ok: false, reason: 'none' }` döner, hiçbir şey saklanmaz); katkıcının aynı kodu tekrar kaydetmesi (`same`) örtülü artı oy yazmaz.

Katkıcı listesi: `POST /api/contribute` `same` (arşivdeki kodu doğrulamak) da gönderen için bir `contributions` satırı (`status = 'same'`) yazar (kişi ve (trial, seed) başına en fazla bir `added`/`same` satırı, Discord mesajı yok); `/api/codes` `contributors[].count` kişinin `added` veya `same` satırı olan ayrı (trial, seed) sayısıdır. `by` ve `own` yalnızca `added` satırına bakar.

Arşiv (`data/community.json`) uygulama sahibinindir: sahibin `users` satırı varken arşivdeki her kaydın `by`'ı sahibin kartıdır, sahip için `own: true` olur, sahip arşiv kodlarına oy veremez (404 `none`) ve sahibin `contributors` sayısına arşivin her (trial, seed)'i girer. Sahip bilinmiyorsa arşiv eskisi gibi `by`'sızdır. Bir kaydı ekleyenin o kayda verdiği (kayıt onun olmadan önceki) oylar `up`/`down`/`mine`'a sayılmaz.

Geri çekme: `POST /api/contribute?op=withdraw` (13. fonksiyon olmasın diye contribute içinde; aynı kimlik doğrulama, günlük katkı sınırı uygulanmaz; gövde tam olarak `{ trial, seed }` ya da `{ all: true }`, aksi `400 { error: 'invalid' }`) çağıranın kendi `contributions` satırlarını (her durum) o anahtar için (trial büyük/küçük harf farksız) ya da hepsini siler, başkasının satırına dokunmaz, oylar kalır; cevap `200 { ok: true, removed }`. Kod sürümü tablolardan her istekte hesaplandığı için değişir, önbellek yoktur. En az bir `added` satırı gittiyse #contributor'a tek satır düşer. Ayrı bir hız sınırı yok (silmek ucuz, kimlik doğrulama yeter).

Yanlış bir kodu düzeltmek için doğru kodu `data/community.json`'a ekleyip deploy et (dosya kazanır) ya da Neon SQL editöründe: `UPDATE contributions SET status = 'removed' WHERE trial = '..' AND seed = '..' AND status = 'added';` (sonra doğru kodu gönderen kişinin kaydı için `status = 'added'` yap).

## İletişim

`<PUBLIC_BASE_URL>/contact` sahibin Discord profiline geçici (307) yönlendirmedir (`vercel.json` `redirects`; fonksiyon değildir, 12 sınırına girmez). Uygulamanın Veriler sayfasındaki "Kadrxy'ye yaz" düğmesi bu adresi açar (tarayıcı yalnızca sunucunun adresini açabilir). Profil değişirse yalnızca `vercel.json`'daki adresi değiştirip deploy et.

## Kurulum kontrolü

Deploy sonrası `<PUBLIC_BASE_URL>/api/health` adresini aç: her ortam değişkeni için var/yok, veritabanı, Discord (bot token ve iki kanal) ve GitHub için `ok` / `error` / `missing`, `public_key` ve `owner` için `true` / `false`, komut kaydı için `commands`: `ok` / `pending` / `error` döner (değer göstermez). `"ok": true` olmalı; komut kaydı `ok`'u bozmaz, komut seti değişince bir sonraki açılışta yeniden kaydedilir.
