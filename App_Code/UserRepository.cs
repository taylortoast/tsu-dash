using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

public static class UserRepository
{
    public static List<Dictionary<string, object>> List()
    {
        using (SqlConnection connection = Db.Open())
        using (SqlCommand command = connection.CreateCommand())
        {
            command.CommandText = @"
SELECT u.UserId, u.WindowsUserName, u.DisplayName, u.AssignedSectionId, u.IsActive, u.IsAdmin,
       u.FirstSeenUtc, u.LastLoginUtc, u.CreatedUtc, u.UpdatedUtc,
       s.SectionCode, s.SectionName
FROM dbo.Users u
LEFT JOIN dbo.Sections s ON s.SectionId = u.AssignedSectionId
ORDER BY u.IsActive ASC, u.LastLoginUtc DESC, u.DisplayName, u.WindowsUserName;";
            return ReadUsers(command);
        }
    }

    public static Dictionary<string, object> Get(int userId)
    {
        using (SqlConnection connection = Db.Open())
        using (SqlCommand command = connection.CreateCommand())
        {
            command.CommandText = @"
SELECT u.UserId, u.WindowsUserName, u.DisplayName, u.AssignedSectionId, u.IsActive, u.IsAdmin,
       u.FirstSeenUtc, u.LastLoginUtc, u.CreatedUtc, u.UpdatedUtc,
       s.SectionCode, s.SectionName
FROM dbo.Users u
LEFT JOIN dbo.Sections s ON s.SectionId = u.AssignedSectionId
WHERE u.UserId = @UserId;";
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            List<Dictionary<string, object>> rows = ReadUsers(command);
            return rows.Count == 0 ? null : rows[0];
        }
    }

    public static void Update(Dictionary<string, object> body)
    {
        int userId = Input.Int(body, "userId");
        if (userId <= 0) throw new ArgumentException("UserId is required.");

        string sectionCode = Input.String(body, "sectionCode");
        object sectionId = DBNull.Value;

        using (SqlConnection connection = Db.Open())
        {
            if (!String.IsNullOrWhiteSpace(sectionCode))
            {
                using (SqlCommand findSection = connection.CreateCommand())
                {
                    findSection.CommandText = "SELECT SectionId FROM dbo.Sections WHERE SectionCode = @SectionCode;";
                    findSection.Parameters.Add("@SectionCode", SqlDbType.NVarChar, 10).Value = sectionCode;
                    object found = findSection.ExecuteScalar();
                    if (found == null) throw new ArgumentException("Assigned section is invalid.");
                    sectionId = found;
                }
            }

            using (SqlCommand update = connection.CreateCommand())
            {
                update.CommandText = @"
UPDATE dbo.Users
SET AssignedSectionId = @AssignedSectionId,
    IsActive = @IsActive,
    IsAdmin = @IsAdmin,
    UpdatedUtc = SYSUTCDATETIME()
WHERE UserId = @UserId;";
                update.Parameters.Add("@AssignedSectionId", SqlDbType.Int).Value = sectionId;
                update.Parameters.Add("@IsActive", SqlDbType.Bit).Value = Input.Bool(body, "isActive");
                update.Parameters.Add("@IsAdmin", SqlDbType.Bit).Value = Input.Bool(body, "isAdmin");
                update.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;

                if (update.ExecuteNonQuery() == 0) throw new ArgumentException("User was not found.");
            }
        }
    }

    public static void SetStatus(int userId, bool isActive)
    {
        using (SqlConnection connection = Db.Open())
        using (SqlCommand command = connection.CreateCommand())
        {
            command.CommandText = @"
UPDATE dbo.Users
SET IsActive = @IsActive,
    UpdatedUtc = SYSUTCDATETIME()
WHERE UserId = @UserId;";
            command.Parameters.Add("@IsActive", SqlDbType.Bit).Value = isActive;
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            if (command.ExecuteNonQuery() == 0) throw new ArgumentException("User was not found.");
        }
    }

    public static void Delete(int userId)
    {
        using (SqlConnection connection = Db.Open())
        using (SqlCommand command = connection.CreateCommand())
        {
            command.CommandText = @"
DELETE FROM dbo.Users
WHERE UserId = @UserId
  AND NOT EXISTS (SELECT 1 FROM dbo.Posts WHERE CreatedByUserId = @UserId OR UpdatedByUserId = @UserId);";
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            if (command.ExecuteNonQuery() == 0)
            {
                throw new ArgumentException("User was not found or has post history. Deactivate the account instead.");
            }
        }
    }

    public static List<Dictionary<string, object>> Sections()
    {
        using (SqlConnection connection = Db.Open())
        using (SqlCommand command = connection.CreateCommand())
        {
            command.CommandText = "SELECT SectionId, SectionCode, SectionName, SortOrder FROM dbo.Sections ORDER BY SortOrder;";
            List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
            using (SqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    rows.Add(new Dictionary<string, object>
                    {
                        { "sectionId", Convert.ToInt32(reader["SectionId"]) },
                        { "sectionCode", Convert.ToString(reader["SectionCode"]) },
                        { "sectionName", Convert.ToString(reader["SectionName"]) },
                        { "sortOrder", Convert.ToInt32(reader["SortOrder"]) }
                    });
                }
            }

            return rows;
        }
    }

    private static List<Dictionary<string, object>> ReadUsers(SqlCommand command)
    {
        List<Dictionary<string, object>> users = new List<Dictionary<string, object>>();
        using (SqlDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                users.Add(new Dictionary<string, object>
                {
                    { "userId", Convert.ToInt32(reader["UserId"]) },
                    { "windowsUserName", Convert.ToString(reader["WindowsUserName"]) },
                    { "displayName", DbValue.String(reader["DisplayName"]) },
                    { "assignedSectionId", DbValue.NullableInt(reader["AssignedSectionId"]) },
                    { "sectionCode", DbValue.String(reader["SectionCode"]) },
                    { "sectionName", DbValue.String(reader["SectionName"]) },
                    { "isActive", Convert.ToBoolean(reader["IsActive"]) },
                    { "isAdmin", Convert.ToBoolean(reader["IsAdmin"]) },
                    { "firstSeenUtc", DbValue.DateTimeUtc(Convert.ToDateTime(reader["FirstSeenUtc"])) },
                    { "lastLoginUtc", reader["LastLoginUtc"] == DBNull.Value ? null : DbValue.DateTimeUtc(Convert.ToDateTime(reader["LastLoginUtc"])) },
                    { "createdUtc", DbValue.DateTimeUtc(Convert.ToDateTime(reader["CreatedUtc"])) },
                    { "updatedUtc", DbValue.DateTimeUtc(Convert.ToDateTime(reader["UpdatedUtc"])) }
                });
            }
        }

        return users;
    }
}
