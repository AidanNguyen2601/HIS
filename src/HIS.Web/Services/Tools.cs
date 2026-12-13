using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Xml;
using Microsoft.Extensions.Options;

namespace HIS.Web.Services;

/// <summary>Mã xác thực 2 lớp theo thời gian (RFC 6238, SHA-1, 6 số, 30 giây) – dùng được với Google / Microsoft Authenticator</summary>
public static class Totp
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    public const int StepSeconds = 30;

    public static string NewSecret() => ToBase32(RandomNumberGenerator.GetBytes(20));

    public static string ToBase32(byte[] data)
    {
        var sb = new StringBuilder();
        int bits = 0, value = 0;
        foreach (var b in data)
        {
            value = ((value << 8) | b) & 0xFFFF; bits += 8;
            while (bits >= 5) { sb.Append(Alphabet[(value >> (bits - 5)) & 31]); bits -= 5; }
        }
        if (bits > 0) sb.Append(Alphabet[(value << (5 - bits)) & 31]);
        return sb.ToString();
    }

    public static byte[] FromBase32(string text)
    {
        var bytes = new List<byte>();
        int bits = 0, value = 0;
        foreach (var c in text.ToUpperInvariant())
        {
            var i = Alphabet.IndexOf(c);
            if (i < 0) continue;
            value = ((value << 5) | i) & 0xFFFF; bits += 5;
            if (bits >= 8) { bytes.Add((byte)(value >> (bits - 8))); bits -= 8; }
        }
        return bytes.ToArray();
    }

    public static long Step(DateTime utc) => (long)(utc - DateTime.UnixEpoch).TotalSeconds / StepSeconds;

    public static string Code(byte[] key, long step)
    {
        var counter = BitConverter.GetBytes(step);
        if (BitConverter.IsLittleEndian) Array.Reverse(counter);
        var hash = HMACSHA1.HashData(key, counter);
        var at = hash[^1] & 0x0F;
        var number = ((hash[at] & 0x7F) << 24) | (hash[at + 1] << 16) | (hash[at + 2] << 8) | hash[at + 3];
        return (number % 1_000_000).ToString("000000");
    }

    /// <summary>Trả bước thời gian khớp (cho lệch 1 bước) hoặc null; không nhận lại bước đã dùng</summary>
    public static long? Verify(string secret, string? code, long lastStep, DateTime utc)
    {
        code = code?.Replace(" ", "");
        if (code is not { Length: 6 }) return null;
        var key = FromBase32(secret);
        var now = Step(utc);
        for (var step = now - 1; step <= now + 1; step++)
            if (step > lastStep && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Code(key, step)), Encoding.ASCII.GetBytes(code)))
                return step;
        return null;
    }

    public static string Uri(string issuer, string account, string secret) =>
        $"otpauth://totp/{System.Uri.EscapeDataString(issuer)}:{System.Uri.EscapeDataString(account)}?secret={secret}&issuer={System.Uri.EscapeDataString(issuer)}";
}

/// <summary>Cấu hình chữ ký số của đơn vị (appsettings.json → "Signing")</summary>
public class SigningSettings
{
    /// <summary>Tệp chứng thư PKCS#12 (.pfx / .p12). Để trống = chưa ký số.</summary>
    public string PfxPath { get; set; } = "";
    public string PfxPassword { get; set; } = "";
}

/// <summary>
/// Ký số bằng chứng thư dạng tệp của đơn vị. Chưa hỗ trợ USB token hay ký số từ xa theo từng người ký.
/// </summary>
public class SigningService
{
    private readonly SigningSettings _cfg;
    public SigningService(IOptions<SigningSettings> cfg) => _cfg = cfg.Value;

    public bool Enabled => !string.IsNullOrWhiteSpace(_cfg.PfxPath);

    private X509Certificate2 Load()
    {
        if (!File.Exists(_cfg.PfxPath)) throw new BusinessException(HIS.Web.Infrastructure.Lang.L("Không đọc được tệp chứng thư số. Kiểm tra cấu hình Signing."));
        var cert = X509CertificateLoader.LoadPkcs12FromFile(_cfg.PfxPath, _cfg.PfxPassword);
        if (cert.NotAfter < DateTime.Now || cert.NotBefore > DateTime.Now)
            throw new BusinessException(HIS.Web.Infrastructure.Lang.L("Chứng thư số đã hết hạn hoặc chưa có hiệu lực."));
        return cert;
    }

    public (string Signature, string Certificate, string Subject) Sign(string text)
    {
        using var cert = Load();
        var data = Encoding.UTF8.GetBytes(text);
        byte[] signature;
        using (var rsa = cert.GetRSAPrivateKey())
        {
            if (rsa != null) signature = rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            else
            {
                using var ec = cert.GetECDsaPrivateKey() ?? throw new BusinessException(HIS.Web.Infrastructure.Lang.L("Chứng thư không có khóa bí mật dùng để ký."));
                signature = ec.SignData(data, HashAlgorithmName.SHA256);
            }
        }
        return (Convert.ToBase64String(signature), Convert.ToBase64String(cert.RawData), cert.Subject);
    }

    public static bool Verify(string text, string signature, string certificate)
    {
        using var cert = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(certificate));
        var data = Encoding.UTF8.GetBytes(text);
        using var rsa = cert.GetRSAPublicKey();
        if (rsa != null) return rsa.VerifyData(data, Convert.FromBase64String(signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var ec = cert.GetECDsaPublicKey();
        return ec != null && ec.VerifyData(data, Convert.FromBase64String(signature), HashAlgorithmName.SHA256);
    }

    /// <summary>Ký toàn tài liệu XML (XMLDSig bao trong), đặt chữ ký vào phần tử cho trước ở gốc</summary>
    public string SignXml(string xml, string holderElement)
    {
        using var cert = Load();
        using var key = cert.GetRSAPrivateKey() ?? throw new BusinessException(HIS.Web.Infrastructure.Lang.L("Ký tệp XML cần chứng thư RSA."));
        var doc = new XmlDocument { PreserveWhitespace = true };
        doc.LoadXml(xml);
        var holder = doc.CreateElement(holderElement);
        doc.DocumentElement!.AppendChild(holder);
        var signed = new SignedXml(doc) { SigningKey = key };
        var reference = new Reference("") { DigestMethod = SignedXml.XmlDsigSHA256Url };
        reference.AddTransform(new XmlDsigEnvelopedSignatureTransform());
        signed.AddReference(reference);
        signed.SignedInfo!.SignatureMethod = SignedXml.XmlDsigRSASHA256Url;
        var info = new KeyInfo();
        info.AddClause(new KeyInfoX509Data(cert));
        signed.KeyInfo = info;
        signed.ComputeSignature();
        holder.AppendChild(doc.ImportNode(signed.GetXml(), true));
        return doc.OuterXml;
    }

    public static bool VerifyXml(string xml)
    {
        var doc = new XmlDocument { PreserveWhitespace = true };
        doc.LoadXml(xml);
        if (doc.GetElementsByTagName("Signature", SignedXml.XmlDsigNamespaceUrl) is not { Count: 1 } nodes) return false;
        var signed = new SignedXml(doc);
        signed.LoadXml((XmlElement)nodes[0]!);
        return signed.CheckSignature();
    }
}

/// <summary>Mã QR trên thẻ CCCD gắn chip: số CCCD|số CMND|họ tên|ngày sinh ddMMyyyy|giới tính|địa chỉ|ngày cấp</summary>
public record CccdQr(string IdentityNo, string FullName, DateTime DateOfBirth, HIS.Web.Models.Entities.Gender Gender, string Address)
{
    public static CccdQr? Parse(string? text)
    {
        var p = (text ?? "").Trim().Split('|');
        if (p.Length < 6 || p[0].Length != 12 || !p[0].All(char.IsAsciiDigit) || string.IsNullOrWhiteSpace(p[2])) return null;
        if (!DateTime.TryParseExact(p[3], "ddMMyyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob)) return null;
        var gender = p[4].Trim().Equals("Nam", StringComparison.OrdinalIgnoreCase) ? HIS.Web.Models.Entities.Gender.Male
            : p[4].Trim().Equals("Nữ", StringComparison.OrdinalIgnoreCase) ? HIS.Web.Models.Entities.Gender.Female : HIS.Web.Models.Entities.Gender.Unknown;
        return new CccdQr(p[0], p[2].Trim().ToUpper(), dob, gender, p[5].Trim());
    }
}
