using System.Collections.Generic;
using System.Web;

public class AuthWhoAmI : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        AppUser user = CurrentUser.Ensure(context);
        Json.Ok(context, new Dictionary<string, object>
        {
            { "user", CurrentUser.ToJson(user) }
        });
    }
}

public class AuthRoute : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        AppUser user = CurrentUser.Ensure(context);
        string status = CurrentUser.GetAccessStatus(user);
        string target = status == "active" ? "section-dashboard.html" : "access-pending.html";

        Json.Ok(context, new Dictionary<string, object>
        {
            { "user", CurrentUser.ToJson(user) },
            { "target", target },
            { "status", status }
        });
    }
}

public class PostsList : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        AppUser user = CurrentUser.RequireActive(context);
        string sectionCode = context.Request.QueryString["section"] ?? "";
        Json.Ok(context, new Dictionary<string, object>
        {
            { "user", CurrentUser.ToJson(user) },
            { "posts", PostRepository.ListForUser(user, sectionCode) }
        });
    }
}

public class PostsGet : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        AppUser user = CurrentUser.RequireActive(context);
        int postId = 0;
        int.TryParse(context.Request.QueryString["postId"], out postId);
        if (postId <= 0) throw new System.ArgumentException("PostId is required.");

        Dictionary<string, object> post = PostRepository.GetForUser(user, postId);
        if (post == null) throw new System.ArgumentException("Post was not found.");

        Json.Ok(context, new Dictionary<string, object> { { "post", post } });
    }
}

public class PostsCreate : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        AppUser user = CurrentUser.RequireActive(context);
        Dictionary<string, object> body = Json.ReadBody(context);
        int postId = PostRepository.Create(user, body);
        PublicBoardRealtimeHub.BroadcastBoardChanged("post-created");
        Json.Ok(context, new Dictionary<string, object> { { "postId", postId } });
    }
}

public class PostsUpdate : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        AppUser user = CurrentUser.RequireActive(context);
        Dictionary<string, object> body = Json.ReadBody(context);
        PostRepository.Update(user, body);
        PublicBoardRealtimeHub.BroadcastBoardChanged("post-updated");
        Json.Ok(context, new Dictionary<string, object> { { "updated", true } });
    }
}

public class PostsSetStatus : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        AppUser user = CurrentUser.RequireActive(context);
        Dictionary<string, object> body = Json.ReadBody(context);
        int postId = Input.Int(body, "postId");
        bool isActive = Input.Bool(body, "isActive");
        if (postId <= 0) throw new System.ArgumentException("PostId is required.");

        PostRepository.SetStatus(user, postId, isActive);
        PublicBoardRealtimeHub.BroadcastBoardChanged(isActive ? "post-activated" : "post-deactivated");
        Json.Ok(context, new Dictionary<string, object> { { "updated", true } });
    }
}

public class PublicBoardActivePosts : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        Json.Ok(context, new Dictionary<string, object>
        {
            { "posts", PostRepository.ListPublic() },
            { "sections", UserRepository.Sections() }
        });
    }
}

public class UsersList : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        AppUser user = CurrentUser.RequireAdmin(context);
        Json.Ok(context, new Dictionary<string, object>
        {
            { "user", CurrentUser.ToJson(user) },
            { "users", UserRepository.List() },
            { "sections", UserRepository.Sections() }
        });
    }
}

public class UsersGet : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        CurrentUser.RequireAdmin(context);
        int userId = 0;
        int.TryParse(context.Request.QueryString["userId"], out userId);
        if (userId <= 0) throw new System.ArgumentException("UserId is required.");

        Dictionary<string, object> user = UserRepository.Get(userId);
        if (user == null) throw new System.ArgumentException("User was not found.");
        Json.Ok(context, new Dictionary<string, object> { { "selectedUser", user } });
    }
}

public class UsersUpdate : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        CurrentUser.RequireAdmin(context);
        UserRepository.Update(Json.ReadBody(context));
        Json.Ok(context, new Dictionary<string, object> { { "updated", true } });
    }
}

public class UsersSetStatus : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        CurrentUser.RequireAdmin(context);
        Dictionary<string, object> body = Json.ReadBody(context);
        int userId = Input.Int(body, "userId");
        bool isActive = Input.Bool(body, "isActive");
        if (userId <= 0) throw new System.ArgumentException("UserId is required.");
        UserRepository.SetStatus(userId, isActive);
        Json.Ok(context, new Dictionary<string, object> { { "updated", true } });
    }
}

public class UsersDelete : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        CurrentUser.RequireAdmin(context);
        Dictionary<string, object> body = Json.ReadBody(context);
        int userId = Input.Int(body, "userId");
        if (userId <= 0) throw new System.ArgumentException("UserId is required.");
        UserRepository.Delete(userId);
        Json.Ok(context, new Dictionary<string, object> { { "deleted", true } });
    }
}

public class RumpSearch : JsonHandler
{
    protected override void Handle(HttpContext context)
    {
        AppUser user = CurrentUser.RequireActive(context);
        if (user.SectionCode != "TSUL" && user.SectionCode != "TSUS")
        {
            throw new System.UnauthorizedAccessException("RUMP prefill is limited to TSUL and TSUS.");
        }

        Json.Ok(context, new Dictionary<string, object>
        {
            { "items", new object[0] },
            { "message", "RUMP tables and fields are not configured yet. This endpoint is a prefill-only placeholder." }
        });
    }
}

public class RumpPrefill : RumpSearch
{
}
