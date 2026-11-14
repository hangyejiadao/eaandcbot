using Newtonsoft.Json;

namespace OpenOrders.Application.SuperEa;

/// <summary>SuperEa 配置的 JSON 序列化约定：与 SuperEa.dll 完全相同的 Newtonsoft 默认设置（属性名原样、枚举写数值、本地时间 ISO 格式），保证导出的 {品种}Config.json 可被 DLL 的 SetInitJson 直接读入，条件组 JSON 列与导出文件中的片段逐字一致。</summary>
public static class SuperEaConfigJson
{
    /// <summary>把一份完整配置序列化为与 DLL 写盘一致的 JSON 文本。</summary>
    /// <param name="summary">待序列化的配置。</param>
    /// <returns>JSON 文本。</returns>
    public static string Serialize(StrategySummary summary)
    {
        return JsonConvert.SerializeObject(summary);
    }

    /// <summary>把 JSON 文本反序列化为完整配置；文本非法时返回 null。集合属性使用整体替换口径：提交的 JSON 是完整配置，若沿用 Newtonsoft 默认的向既有集合追加，构造函数预置的两条默认条件会被重复带入并排在真实条件之前。</summary>
    /// <param name="json">配置 JSON 文本。</param>
    /// <returns>配置对象；解析失败时为 null。</returns>
    public static StrategySummary? Deserialize(string json)
    {
        var settings = new JsonSerializerSettings
        {
            ObjectCreationHandling = ObjectCreationHandling.Replace
        };
        return JsonConvert.DeserializeObject<StrategySummary>(json, settings);
    }

    /// <summary>把一个条件组序列化为入库用的 JSON 文本。</summary>
    /// <typeparam name="T">条件实体类型。</typeparam>
    /// <param name="value">条件组对象（列表、数组或单个实体）。</param>
    /// <returns>JSON 文本。</returns>
    public static string SerializeValue<T>(T value)
    {
        return JsonConvert.SerializeObject(value);
    }

    /// <summary>把入库的条件组 JSON 读回为条件列表。</summary>
    /// <typeparam name="T">条件实体类型。</typeparam>
    /// <param name="json">条件组 JSON 文本。</param>
    /// <returns>条件列表；文本为空或非法时为空列表。</returns>
    public static List<T> DeserializeList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<T>();
        }

        List<T>? items = JsonConvert.DeserializeObject<List<T>>(json);
        return items ?? new List<T>();
    }

    /// <summary>把入库的单个条件实体 JSON 读回。</summary>
    /// <typeparam name="T">条件实体类型。</typeparam>
    /// <param name="json">实体 JSON 文本。</param>
    /// <returns>实体对象；文本为空或非法时为 null。</returns>
    public static T? DeserializeValue<T>(string? json)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        return JsonConvert.DeserializeObject<T>(json);
    }
}

/// <summary>SuperEa 配置保存接口的统一反馈。</summary>
/// <param name="Success">操作是否成功。</param>
/// <param name="Message">给用户看的中文反馈。</param>
public sealed record SuperEaConfigOperationDto(bool Success, string Message);

/// <summary>SuperEa 配置经 WebSocket 发送到 EA 的结果反馈。</summary>
/// <param name="Success">EA 是否明确应答已接受配置。</param>
/// <param name="Message">给用户看的中文反馈，发送失败时说明原因。</param>
/// <param name="EaResponse">EA 的原始应答文本；未连通 EA 时为空。</param>
public sealed record SuperEaPushResultDto(bool Success, string Message, string? EaResponse);
