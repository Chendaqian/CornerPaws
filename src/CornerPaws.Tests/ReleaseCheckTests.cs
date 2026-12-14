using CornerPaws.Core.Services;
using System;
using Xunit;

namespace CornerPaws.Tests
{
    /// <summary>
    /// 验证 GitHub 发布标签的解析规则
    /// </summary>
    public class ReleaseCheckTests
    {
        /// <summary>
        /// 解析带 v 前缀的标签，并把零修订号规范为三段版本
        /// </summary>
        /// <param name="tag">发布标签</param>
        /// <param name="expected">预期版本</param>
        [Theory]
        [InlineData("v1.0.0", "1.0.0")]
        [InlineData("1.0.0.0", "1.0.0")]
        [InlineData("V2.10.3", "2.10.3")]
        [InlineData("v1.2.3.4", "1.2.3.4")]
        public void ParsesReleaseTagsAndNormalizesZeroRevision(string tag, string expected)
        {
            Version actual = ReleaseCheck.ParseVersion($"{{\"tag_name\":\"{tag}\"}}");

            Assert.Equal(new Version(expected), actual);
        }

        /// <summary>
        /// 拒绝缺失或非稳定版本号
        /// </summary>
        /// <param name="response">GitHub 响应</param>
        [Theory]
        [InlineData("{}")]
        [InlineData("{\"tag_name\":\"v1.0.0-beta\"}")]
        public void RejectsMissingOrInvalidStableVersion(string response)
        {
            Assert.Throws<FormatException>(() => ReleaseCheck.ParseVersion(response));
        }
    }
}