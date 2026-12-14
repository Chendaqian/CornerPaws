using Newtonsoft.Json.Linq;
using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CornerPaws.Core.Services;

/// <summary>
/// 查询 GitHub 上的最新发布版本
/// </summary>
internal static class ReleaseCheck
{
    /// <summary>
    /// GitHub 仓库的 owner/name
    /// </summary>
    internal const string Repository = "Chendaqian/CornerPaws";

    /// <summary>
    /// 项目主页地址
    /// </summary>
    internal const string ProjectUrl = "https://github.com/" + Repository;

    /// <summary>
    /// 发布列表地址
    /// </summary>
    internal const string ReleasesUrl = ProjectUrl + "/releases";

    /// <summary>
    /// 当前程序集版本
    /// </summary>
    internal static readonly Version CurrentVersion = new Version(typeof(ReleaseCheck).Assembly.GetName().Version.ToString(3));

    /// <summary>
    /// 查询发布信息使用的 HTTP 客户端
    /// </summary>
    private static readonly HttpClient _client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>
    /// 请求最新发布版本，仓库还没有发布时返回 null
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>最新版本号，没有发布时为 null</returns>
    internal static async Task<Version> GetLatestVersionAsync(CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repository}/releases/latest");
        request.Headers.UserAgent.ParseAdd($"CornerPaws/{CurrentVersion}");
        using HttpResponseMessage response = await _client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();

        return ParseVersion(await response.Content.ReadAsStringAsync(cancellationToken));
    }

    /// <summary>
    /// 解析发布标签，去掉 v 前缀并规范版本号
    /// </summary>
    /// <param name="json">包含 tag_name 的 GitHub 响应</param>
    /// <returns>规范化的版本号，修订号为 0 时省略</returns>
    internal static Version ParseVersion(string json)
    {
        string tag = (string)JObject.Parse(json)["tag_name"];
        if (string.IsNullOrWhiteSpace(tag))
            throw new FormatException();

        if (tag.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            tag = tag.Substring(1);

        Version version = Version.Parse(tag);
        if (version.Revision > 0)
            return version;

        return new Version(version.Major, version.Minor, Math.Max(0, version.Build));
    }
}