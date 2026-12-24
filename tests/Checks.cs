using Microsoft.AspNetCore.Mvc.Testing;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Text.Json;
using KalaStock;

var dir = Directory.CreateTempSubdirectory();
Environment.SetEnvironmentVariable("SeedDemo", "false");
Environment.SetEnvironmentVariable("ConnectionStrings__Kala", "Data Source=" + dir.FullName + "/test.db;Pooling=False");
Environment.SetEnvironmentVariable("LocalKeys", dir.FullName);
try
{
    using var factory = new WebApplicationFactory<Store>().WithWebHostBuilder(b => b.UseSetting("contentRoot", Path.GetFullPath(".")));
    using var a = factory.CreateClient();
    using var b = factory.CreateClient();
    static void Check(bool ok, string tag)
    {
        if (!ok)
            throw new Exception(tag);
    }

    async Task Form(HttpClient client, string path, params string[] pairs)
    {
        var html = await client.GetStringAsync(path == "login" ? "/login" : "/");
        var token = Regex.Match(html, "name=\u0022__RequestVerificationToken\u0022[^>]*value=\u0022([^\u0022]+)").Groups[1].Value;
        var fields = new Dictionary<string, string>
        {
            {
                "__RequestVerificationToken",
                token
            }
        };
        for (int i = 0; i < pairs.Length; i += 2)
            fields.Add(pairs[i], pairs[i + 1]);
        var r = await client.PostAsync("/" + path, new FormUrlEncodedContent(fields));
        var page = await r.Content.ReadAsStringAsync();
        Check(r.IsSuccessStatusCode && page.Contains("id=\"products\"") && !page.Contains("alert-danger"), path + " " + r.StatusCode);
    }

    async Task<JsonElement> Api(HttpClient c, string method, string path, int expected = 200, object body = null)
    {
        var req = new HttpRequestMessage(new HttpMethod(method), "/api/" + path);
        req.Headers.Add("X-Kala", "1");
        if (body != null)
            req.Content = JsonContent.Create(body);
        var r = await c.SendAsync(req);
        Check((int)r.StatusCode == expected, method + " " + path + " " + r.StatusCode);
        return expected is 200 or 201 ? await r.Content.ReadFromJsonAsync<JsonElement>() : default;
    }

    await Api(a, "GET", "products", 401);
    var pwd = Guid.NewGuid().ToString();
    await Form(a, "login", "name", "admin", "password", pwd, "register", "true");
    await Form(b, "login", "name", "staff", "password", pwd, "register", "true");
    Check((await a.GetStringAsync("/swagger/v1/swagger.json")).Contains("/api/products"), "Swagger");
    await Form(a, "category", "title", "Office");
    var cat = (await Api(a, "GET", "categories"))[0].GetProperty("id").GetInt32();
    var item = new ItemInput("Paper", "12345670", cat);
    await Api(b, "POST", "products", 403, item);
    await Api(a, "POST", "products", 400, item with { Code = "12345671" });
    var path = "products/" + (await Api(a, "POST", "products", 201, item)).GetProperty("id");
    await Api(a, "POST", "products", 409, item with { Code = "00000012345670" });
    await Api(a, "PUT", path, 204, item with { Name = "A4" });
    Check((await Api(a, "GET", "gtin/12345670")).GetProperty("product").GetProperty("name").GetString() == "A4", "GTIN lookup");
    foreach (var code in new[]
    {
        "96385074",
        "036000291452",
        "4006381333931",
        "10012345000017"
    }

    )
        Check((await Api(a, "GET", "gtin/" + code)).GetProperty("valid").GetBoolean(), code);
    await Form(a, "role", "id", "2", "role", "Operator");
    await Form(b, "login", "name", "staff", "password", pwd);
    await Api(b, "POST", path + "/stock", 200, new { delta = 5 });
    await Api(a, "DELETE", path, 409);
    await Api(b, "POST", path + "/stock", 400, new { delta = -6 });
    await Form(b, "adjust", "id", "1", "delta", "-5");
    await Api(a, "DELETE", path, 204);
    await Api(a, "GET", path, 404);
    await Form(a, "product", "Name", "Pencil", "Code", "12345670", "CategoryId", cat.ToString(), "Minimum", "2");
    Check((await Api(a, "GET", "products?q=12345670"))[0].GetProperty("name").GetString() == "Pencil", "MVC create and search");
    var csv = await a.GetStringAsync("/inventory.csv?q=Pencil");
    Check(csv.Contains("Pencil") && csv.Contains("12345670"), "CSV export");
    Check(!((await a.GetStringAsync("/inventory.csv?q=absent")).Contains("Pencil")), "Filtered CSV");
    Check(Csv.Cell("=A1") == "\"'=A1\"", "Spreadsheet escaping");
    Check((await a.GetStringAsync("/?edit=2")).Contains("name=\"Revision\""), "Editor");
    Check((await a.GetStringAsync("/?category=999")).Contains("Pencil") == false, "Category filter");
    Check((await a.GetStringAsync("/?low=true")).Contains("Pencil"), "Low stock filter");
    Check((await b.GetStringAsync("/")).Contains("id=\"users\"") == false, "Restricted management");
    Check((int)(await a.PostAsync("/delete", new FormUrlEncodedContent(new Dictionary<string, string> { { "id", "2" } }))).StatusCode == 400, "Missing form token");
    Check((int)(await a.DeleteAsync("/api/products/2")).StatusCode == 400, "Missing API header");
    await Api(a, "POST", "products/2/stock", 200, new { delta = 8 });
    var stale = await a.GetStringAsync("/?edit=2");
    var token = Regex.Match(stale, "name=\u0022__RequestVerificationToken\u0022[^>]*value=\u0022([^\u0022]+)").Groups[1].Value;
    var response = await a.PostAsync("/product", new FormUrlEncodedContent(new Dictionary<string, string> { { "__RequestVerificationToken", token }, { "id", "2" }, { "Revision", "1" }, { "Name", "Stale" }, { "Code", "12345670" }, { "CategoryId", cat.ToString() }, { "Minimum", "5" } }));
    Check((await response.Content.ReadAsStringAsync()).Contains("alert-danger"), "Stale revision rejected");
    Check((await Api(a, "GET", "products/2")).GetProperty("name").GetString() == "Pencil", "Current version preserved");
}
finally
{
    dir.Delete(true);
}
