using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace Softbeam
{
    internal static class UpdateKey
    {
        static byte[] PublicKey()
        {
#if TEST
            return Checks.Signer.Key.Export(CngKeyBlobFormat.EccPublicBlob);
#else
            using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Softbeam.UpdateKey"))
            using (var reader=new StreamReader(stream))
                return Convert.FromBase64String(reader.ReadToEnd());
#endif
        }

        // The release service supplies metadata. Only this embedded key grants install permission.
        internal static bool Verify(byte[] hash,byte[] signature)
        {
            if (hash==null || hash.Length!=32 || signature==null || signature.Length!=64) return false;
            try
            {
                using (var key=CngKey.Import(PublicKey(),CngKeyBlobFormat.EccPublicBlob))
                using (var verifier=new ECDsaCng(key))
                    return verifier.VerifyHash(hash,signature);
            }
            catch (CryptographicException) { return false; }
        }
    }
}
