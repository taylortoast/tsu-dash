using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Web;
using System.Web.Script.Serialization;

public class AppUser
{
    public int UserId;
    public string WindowsUserName;
    public string DisplayName;
    public int? AssignedSectionId;
    public string SectionCode;
    public string SectionName;
    public bool IsActive;
    public bool IsAdmin;
}

public static class Db
{
    public static SqlConnection Open()
    {
        ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["TSUDashboardDb"];
        if (settings == null || String.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException("Missing TSUDashboardDb connection string.");
        }

        SqlConnection connection = new SqlConnection(settings.ConnectionString);
        connection.Open();
        return connection;
    }
}

public static class Json
{
    private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();

    public static Dictionary<string, object> ReadBody(HttpContext context)
    {
        context.Request.InputStream.Position = 0;
        string body = new StreamReader(context.Request.InputStream).ReadToEnd();
        if (String.IsNullOrWhiteSpace(body))
        {
            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        }

        object parsed = Serializer.DeserializeObject(body);
        Dictionary<string, object> dict = parsed as Dictionary<string, object>;
        return dict ?? new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    }

    public static void Ok(HttpContext context, object data)
    {
        Write(context, 200, true, data, new string[0]);
    }

    public static void Error(HttpContext context, int statusCode, string message)
    {
        Write(context, statusCode, false, null, new string[] { message });
    }

    public static void ValidationError(HttpContext context, IList<string> errors)
    {
        Write(context, 400, false, null, errors);
    }

    private static void Write(HttpContext context, int statusCode, bool ok, object data, object errors)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        context.Response.Write(Serializer.Serialize(new Dictionary<string, object>
        {
            { "ok", ok },
            { "data", data },
            { "errors", errors }
        }));
    }
}

public abstract class JsonHandler : IHttpHandler
{
    public bool IsReusable { get { return false; } }

    public void ProcessRequest(HttpContext context)
    {
        try
        {
            Handle(context);
        }
        catch (UnauthorizedAccessException ex)
        {
            Json.Error(context, 403, ex.Message);
        }
        catch (ArgumentException ex)
        {
            Json.Error(context, 400, ex.Message);
        }
        catch (Exception ex)
        {
            Json.Error(context, 500, ex.Message);
        }
    }

    protected abstract void Handle(HttpContext context);
}

public static class CurrentUser
{
    public static AppUser Ensure(HttpContext context)
    {
        string windowsUserName = GetWindowsUserName(context);
        string displayName = GetDisplayName(context, windowsUserName);

        using (SqlConnection connection = Db.Open())
        {
            AppUser user = FindByWindowsUserName(connection, windowsUserName);
            if (user == null)
            {
                using (SqlCommand insert = connection.CreateCommand())
                {
                    insert.CommandText = @"
INSERT dbo.Users (WindowsUserName, DisplayName, LastLoginUtc)
VALUES (@WindowsUserName, @DisplayName, SYSUTCDATETIME());";
                    insert.Parameters.Add("@WindowsUserName", SqlDbType.NVarChar, 150).Value = windowsUserName;
                    insert.Parameters.Add("@DisplayName", SqlDbType.NVarChar, 150).Value = (object)displayName ?? DBNull.Value;
                    insert.ExecuteNonQuery();
                }
            }
            else
            {
                using (SqlCommand update = connection.CreateCommand())
                {
                    update.CommandText = @"
UPDATE dbo.Users
SET LastLoginUtc = SYSUTCDATETIME(),
    DisplayName = COALESCE(NULLIF(DisplayName, N''), @DisplayName),
    UpdatedUtc = SYSUTCDATETIME()
WHERE WindowsUserName = @WindowsUserName;";
                    update.Parameters.Add("@WindowsUserName", SqlDbType.NVarChar, 150).Value = windowsUserName;
                    update.Parameters.Add("@DisplayName", SqlDbType.NVarChar, 150).Value = (object)displayName ?? DBNull.Value;
                    update.ExecuteNonQuery();
                }
            }

            return FindByWindowsUserName(connection, windowsUserName);
        }
    }

    public static AppUser RequireActive(HttpContext context)
    {
        AppUser user = Ensure(context);
        if (user == null || !user.IsActive || !user.AssignedSectionId.HasValue)
        {
            throw new UnauthorizedAccessException("Active application access and section assignment are required.");
        }

        return user;
    }

    public static AppUser RequireAdmin(HttpContext context)
    {
        AppUser user = RequireActive(context);
        if (!user.IsAdmin)
        {
            throw new UnauthorizedAccessException("TSU admin access is required.");
        }

        return user;
    }

    public static Dictionary<string, object> ToJson(AppUser user)
    {
        return new Dictionary<string, object>
        {
            { "userId", user.UserId },
            { "windowsUserName", user.WindowsUserName },
            { "displayName", user.DisplayName },
            { "assignedSectionId", user.AssignedSectionId.HasValue ? (object)user.AssignedSectionId.Value : null },
            { "sectionCode", user.SectionCode },
            { "sectionName", user.SectionName },
            { "isActive", user.IsActive },
            { "isAdmin", user.IsAdmin },
            { "accessStatus", GetAccessStatus(user) }
        };
    }

    public static string GetAccessStatus(AppUser user)
    {
        if (user == null) return "unknown";
        if (!user.IsActive) return "pending";
        if (!user.AssignedSectionId.HasValue) return "unassigned";
        return "active";
    }

    private static string GetWindowsUserName(HttpContext context)
    {
        string name = null;
        if (context.User != null && context.User.Identity != null && context.User.Identity.IsAuthenticated)
        {
            name = context.User.Identity.Name;
        }

        if (String.IsNullOrWhiteSpace(name)) name = context.Request.ServerVariables["LOGON_USER"];
        if (String.IsNullOrWhiteSpace(name)) name = context.Request.ServerVariables["REMOTE_USER"];
        if (String.IsNullOrWhiteSpace(name))
        {
            throw new UnauthorizedAccessException("IIS did not provide an authenticated Windows/CAC identity. Confirm Windows Authentication is enabled and Anonymous Authentication is disabled for this application.");
        }

        return name.Trim();
    }

    private static string GetDisplayName(HttpContext context, string windowsUserName)
    {
        string displayName = context.Request.ServerVariables["AUTH_USER"];
        if (String.IsNullOrWhiteSpace(displayName))
        {
            int slash = windowsUserName.LastIndexOf('\\');
            displayName = slash >= 0 ? windowsUserName.Substring(slash + 1) : windowsUserName;
            displayName = displayName.Replace(".", " ").Replace("_", " ");
        }

        return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(displayName.ToLowerInvariant());
    }

    private static AppUser FindByWindowsUserName(SqlConnection connection, string windowsUserName)
    {
        using (SqlCommand command = connection.CreateCommand())
        {
            command.CommandText = @"
SELECT u.UserId, u.WindowsUserName, u.DisplayName, u.AssignedSectionId, u.IsActive, u.IsAdmin,
       s.SectionCode, s.SectionName
FROM dbo.Users u
LEFT JOIN dbo.Sections s ON s.SectionId = u.AssignedSectionId
WHERE u.WindowsUserName = @WindowsUserName;";
            command.Parameters.Add("@WindowsUserName", SqlDbType.NVarChar, 150).Value = windowsUserName;

            using (SqlDataReader reader = command.ExecuteReader())
            {
                if (!reader.Read()) return null;
                return ReadUser(reader);
            }
        }
    }

    public static AppUser ReadUser(SqlDataReader reader)
    {
        AppUser user = new AppUser();
        user.UserId = Convert.ToInt32(reader["UserId"]);
        user.WindowsUserName = Convert.ToString(reader["WindowsUserName"]);
        user.DisplayName = DbValue.String(reader["DisplayName"]);
        user.AssignedSectionId = DbValue.NullableInt(reader["AssignedSectionId"]);
        user.IsActive = Convert.ToBoolean(reader["IsActive"]);
        user.IsAdmin = Convert.ToBoolean(reader["IsAdmin"]);
        user.SectionCode = DbValue.String(reader["SectionCode"]);
        user.SectionName = DbValue.String(reader["SectionName"]);
        return user;
    }
}

public static class DbValue
{
    public static string String(object value)
    {
        return value == null || value == DBNull.Value ? null : Convert.ToString(value);
    }

    public static int? NullableInt(object value)
    {
        return value == null || value == DBNull.Value ? (int?)null : Convert.ToInt32(value);
    }

    public static string Date(DateTime value)
    {
        return value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public static string DateTimeUtc(DateTime value)
    {
        return DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture);
    }
}

public static class Input
{
    public static string String(Dictionary<string, object> body, string key)
    {
        if (!body.ContainsKey(key) || body[key] == null) return "";
        return Convert.ToString(body[key]).Trim();
    }

    public static bool Bool(Dictionary<string, object> body, string key)
    {
        if (!body.ContainsKey(key) || body[key] == null) return false;
        object value = body[key];
        if (value is bool) return (bool)value;
        string text = Convert.ToString(value);
        return text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase) || text.Equals("active", StringComparison.OrdinalIgnoreCase);
    }

    public static int Int(Dictionary<string, object> body, string key)
    {
        if (!body.ContainsKey(key) || body[key] == null) return 0;
        return Convert.ToInt32(body[key]);
    }

    public static DateTime Date(Dictionary<string, object> body, string key)
    {
        string text = String(body, key);
        DateTime value;
        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out value))
        {
            throw new ArgumentException(key + " must be a valid date.");
        }

        return value.Date;
    }
}

public static class Validators
{
    public static List<string> ValidatePost(Dictionary<string, object> body)
    {
        return ValidatePost(body, true);
    }

    public static List<string> ValidatePost(Dictionary<string, object> body, bool requireLatestUpdate)
    {
        List<string> errors = new List<string>();
        Required(body, "title", "Title", 150, errors);
        Required(body, "pointOfContact", "Point of contact", 150, errors);
        Required(body, "description", "Description", 4000, errors);
        if (requireLatestUpdate)
        {
            Required(body, "latestUpdate", "Latest update", 4000, errors);
        }

        string dateText = Input.String(body, "estimatedCompletionDate");
        DateTime ignored;
        if (String.IsNullOrWhiteSpace(dateText))
        {
            errors.Add("Estimated completion date is required.");
        }
        else if (!DateTime.TryParse(dateText, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out ignored))
        {
            errors.Add("Estimated completion date must be valid.");
        }

        return errors;
    }

    private static void Required(Dictionary<string, object> body, string key, string label, int maxLength, List<string> errors)
    {
        string value = Input.String(body, key);
        if (String.IsNullOrWhiteSpace(value))
        {
            errors.Add(label + " is required.");
        }
        else if (value.Length > maxLength)
        {
            errors.Add(label + " must be " + maxLength + " characters or fewer.");
        }
    }
}
