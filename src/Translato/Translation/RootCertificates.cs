using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Translato.Core;

namespace Translato.Translation;

internal static class RootCertificates
{
    private static readonly Lazy<X509Certificate2Collection> Bundled = new(Load);

    private static X509Certificate2Collection Load()
    {
        var roots = new X509Certificate2Collection();
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "cacert.pem");
            if (File.Exists(path)) roots.ImportFromPemFile(path);
        }
        catch (Exception e)
        {
            Log.Error("Корневые сертификаты", e);
        }
        return roots;
    }

    public static bool Validate(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors)
    {
        if (errors == SslPolicyErrors.None) return true;
        if (errors == SslPolicyErrors.RemoteCertificateChainErrors && certificate != null && chain != null &&
            chain.ChainStatus.All(s => s.Status is X509ChainStatusFlags.UntrustedRoot or X509ChainStatusFlags.PartialChain
                or X509ChainStatusFlags.RevocationStatusUnknown or X509ChainStatusFlags.OfflineRevocation) &&
            TrustedByBundle(certificate, chain))
            return true;
        var reasons = (chain?.ChainStatus.Select(s => s.Status.ToString()) ?? []).Prepend(errors.ToString()).Distinct();
        throw new System.Security.Authentication.AuthenticationException(
            "The remote certificate is invalid: " + string.Join(", ", reasons));
    }

    public static bool TrustedByBundle(X509Certificate certificate, X509Chain? original)
    {
        var roots = Bundled.Value;
        if (roots.Count == 0) return false;
        using var leaf = new X509Certificate2(certificate);
        using var custom = new X509Chain();
        custom.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        custom.ChainPolicy.CustomTrustStore.AddRange(roots);
        custom.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        custom.ChainPolicy.ApplicationPolicy.Add(new System.Security.Cryptography.Oid("1.3.6.1.5.5.7.3.1"));
        if (original != null)
            foreach (var element in original.ChainElements)
                if (!element.Certificate.RawDataMemory.Span.SequenceEqual(leaf.RawDataMemory.Span))
                    custom.ChainPolicy.ExtraStore.Add(element.Certificate);
        bool ok = custom.Build(leaf);
        if (ok) Log.Write($"Сертификат {leaf.Subject} принят по встроенному списку корневых сертификатов");
        return ok;
    }
}
