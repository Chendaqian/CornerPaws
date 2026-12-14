using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Paddings;
using Org.BouncyCastle.Crypto.Parameters;
using System;
using System.Security.Cryptography;
using System.Text;

namespace CornerPaws.Core;

/// <summary>
/// 兼容旧版 user.config 的宠物存档加解密
/// </summary>
public static class EncryptDecrypt
{
    // Legacy user.config uses 32-byte salt, IV and Rijndael blocks, not AES blocks.
    private const int BlockBytes = 32;

    /// <summary>
    /// 加密文本，输出由盐、IV 和密文拼接成的 Base64 字符串
    /// </summary>
    /// <param name="plainText">要加密的文本</param>
    /// <param name="passPhrase">用于派生密钥的口令</param>
    /// <returns>Base64 编码的密文</returns>
    public static string EncryptText(string plainText, string passPhrase)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(BlockBytes);
        byte[] iv = RandomNumberGenerator.GetBytes(BlockBytes);
        byte[] encrypted = Transform(Encoding.UTF8.GetBytes(plainText), passPhrase, salt, iv, true);

        return Convert.ToBase64String([.. salt, .. iv, .. encrypted]);
    }

    /// <summary>
    /// 解密旧版存档文本
    /// </summary>
    /// <param name="cipherText">Base64 编码的密文</param>
    /// <param name="passPhrase">用于派生密钥的口令</param>
    /// <returns>解密后的文本</returns>
    /// <exception cref="CryptographicException">密文长度或填充不合法</exception>
    public static string DecryptText(string cipherText, string passPhrase)
    {
        byte[] data = Convert.FromBase64String(cipherText);
        if (data.Length < BlockBytes * 3 || data.Length % BlockBytes != 0)
            throw new CryptographicException();

        byte[] plain = Transform(data[64..], passPhrase, data[..32], data[32..64], false);

        return Encoding.UTF8.GetString(plain);
    }

    /// <summary>
    /// 用 PBKDF2 派生密钥并执行 Rijndael CBC 变换
    /// </summary>
    /// <param name="input">输入数据</param>
    /// <param name="passPhrase">口令</param>
    /// <param name="salt">盐</param>
    /// <param name="iv">初始化向量</param>
    /// <param name="encrypt">true 表示加密，false 表示解密</param>
    /// <returns>变换后的数据</returns>
    private static byte[] Transform(byte[] input, string passPhrase, byte[] salt, byte[] iv, bool encrypt)
    {
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(passPhrase, salt, 1000, HashAlgorithmName.SHA1, BlockBytes);
        PaddedBufferedBlockCipher cipher = new PaddedBufferedBlockCipher(new CbcBlockCipher(new RijndaelEngine(256)));
        try
        {
            cipher.Init(encrypt, new ParametersWithIV(new KeyParameter(key), iv));

            return cipher.DoFinal(input);
        }
        catch (CryptoException error)
        {
            throw new CryptographicException(error.Message, error);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}