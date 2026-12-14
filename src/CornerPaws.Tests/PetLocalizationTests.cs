using CornerPaws.Core.Models;
using Newtonsoft.Json;
using System.Globalization;
using System.Threading;
using Xunit;

namespace CornerPaws.Tests
{
    /// <summary>
    /// 验证宠物信息的本地化选择和英文回退
    /// </summary>
    public class PetInfoTests
    {
        /// <summary>
        /// 按当前语言选择翻译，缺失时回退到英文
        /// </summary>
        /// <param name="cultureName">当前 UI 语言</param>
        /// <param name="expectedName">预期名称</param>
        /// <param name="expectedDescription">预期描述</param>
        [Theory]
        [InlineData("zh-CN", "小狗", "一只桌面宠物")]
        [InlineData("en-US", "Pup", "A desktop pet")]
        [InlineData("fr-FR", "Pup", "A desktop pet")]
        public void FindsLocalizedPetInfoWithEnglishFallback(
            string cultureName, string expectedName, string expectedDescription)
        {
            const string json = """
{ "i18n": [
                { "name": "en-US", "info": { "name": "Pup", "desc": "A desktop pet" } },
                { "name": "zh-CN", "info": { "name": "小狗", "desc": "一只桌面宠物" } }
            ] }
""";
            CultureInfo originalCulture = Thread.CurrentThread.CurrentUICulture;

            try
            {
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
                PetInfo pet = JsonConvert.DeserializeObject<PetInfo>(json);

                Assert.Equal(expectedName, pet.Name);
                Assert.Equal(expectedDescription, pet.Desc);
            }
            finally
            {
                Thread.CurrentThread.CurrentUICulture = originalCulture;
            }
        }
    }
}