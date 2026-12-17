using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Fx3uMonitor.DigitalTwin;

/// <summary>
/// 自動產生本機與區域網路連線使用的自簽 HTTPS (TLS) 憑證，
/// 並提供本機有效區網 IPv4 位址查詢。
/// </summary>
public static class SelfSignedCertificateFactory
{
    /// <summary>
    /// 取得目前電腦所有已啟用且可用的區域網路 IPv4 位址（排除 Loopback 與 169.254.x.x）。
    /// </summary>
    public static IReadOnlyList<IPAddress> GetLocalLanIpv4Addresses()
    {
        var results = new List<IPAddress>();
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                IPInterfaceProperties props = nic.GetIPProperties();
                foreach (UnicastIPAddressInformation uni in props.UnicastAddresses)
                {
                    if (uni.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }

                    byte[] bytes = uni.Address.GetAddressBytes();
                    if (IPAddress.IsLoopback(uni.Address) || (bytes[0] == 169 && bytes[1] == 254))
                    {
                        continue;
                    }

                    if (!results.Contains(uni.Address))
                    {
                        results.Add(uni.Address);
                    }
                }
            }
        }
        catch
        {
            // 網路介面列舉失敗時回傳目前收集到的位址
        }

        return results;
    }

    /// <summary>
    /// 在記憶體中動態產生適用於 Kestrel HTTPS 的自簽 X.509 憑證（含 localhost 與本機所有區網 IP 的 SAN）。
    /// </summary>
    public static X509Certificate2 CreateDevelopmentCertificate(string subjectName = "CN=Fx3uMonitor Local HTTPS")
    {
        using RSA rsa = RSA.Create(2048);
        var request = new CertificateRequest(subjectName, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        request.CertificateExtensions.Add(
            new X509BasicConstraintsExtension(certificateAuthority: false, hasPathLengthConstraint: false, pathLengthConstraint: 0, critical: true));

        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, critical: true));

        request.CertificateExtensions.Add(
            new X509EnhancedKeyUsageExtension(
                new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, // Server Authentication
                critical: true));

        var sanBuilder = new SubjectAlternativeNameBuilder();
        sanBuilder.AddDnsName("localhost");
        if (!string.IsNullOrWhiteSpace(Environment.MachineName))
        {
            sanBuilder.AddDnsName(Environment.MachineName);
        }
        sanBuilder.AddIpAddress(IPAddress.Loopback);
        sanBuilder.AddIpAddress(IPAddress.IPv6Loopback);

        foreach (IPAddress lanIp in GetLocalLanIpv4Addresses())
        {
            sanBuilder.AddIpAddress(lanIp);
        }

        request.CertificateExtensions.Add(sanBuilder.Build());

        DateTimeOffset now = DateTimeOffset.UtcNow;
        using X509Certificate2 ephemeral = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(365));

        // 轉存為 PKCS#12 再重新載入，確保 Windows Schannel / Kestrel 可正常使用私鑰
        byte[] pfxBytes = ephemeral.Export(X509ContentType.Pfx);
        return X509CertificateLoader.LoadPkcs12(
            pfxBytes,
            password: null,
            keyStorageFlags: X509KeyStorageFlags.Exportable | X509KeyStorageFlags.UserKeySet);
    }
}
