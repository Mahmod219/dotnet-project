using System.ComponentModel.DataAnnotations;

var builder = WebApplication.CreateBuilder(args);

// Add core core services to the container
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// In-Memory Database for demonstration purposes
var users = new List<User>
{
    new User { Id = 1, Name = "Mahmod Alayoubi", Email = "mahmod@example.com", Role = "Admin" },
    new User { Id = 2, Name = "Amanda Friday", Email = "amanda@example.com", Role = "HR" }
};

// ============================================================
// STEP 5: INITIALIZE MIDDLEWARE PIPELINE (CORRECT ORDER)
// ============================================================

// 1. Global Exception Handling Middleware (Must be FIRST to catch all downstream errors)
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception ex)
    {
        // Catch unhandled exceptions and return a consistent JSON response
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = 500;
        
        var errorResponse = new { error = "Internal server error.", details = ex.Message };
        await context.Response.WriteAsJsonAsync(errorResponse);
    }
});

// 2. Token-Based Authentication Middleware (Must be SECOND to secure endpoints)
app.Use(async (context, next) =>
{
    // Bypass authentication for Swagger endpoints so the UI remains accessible
    if (context.Request.Path.StartsWithSegments("/swagger") || context.Request.Path.StartsWithSegments("/v1"))
    {
        await next(context);
        return;
    }

    // Check for the custom auth token in the request headers
    if (!context.Request.Headers.TryGetValue("X-Auth-Token", out var extractedToken) || extractedToken != "SecretTechHiveToken123")
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = 401; // Unauthorized
        
        await context.Response.WriteAsJsonAsync(new { error = "Unauthorized. Invalid or missing token." });
        return; // Short-circuit the pipeline
    }

    await next(context);
});

// 3. HTTP Request/Response Logging Middleware (LAST in structural pipeline to log final status)
app.Use(async (context, next) =>
{
    // Log incoming request details
    var requestMethod = context.Request.Method;
    var requestPath = context.Request.Path;
    Console.WriteLine($"[AUDIT LOG] Incoming Request: {requestMethod} {requestPath} at {DateTime.UtcNow}");

    await next(context);

    // Log outgoing response details
    var responseStatus = context.Response.StatusCode;
    Console.WriteLine($"[AUDIT LOG] Outgoing Response: Status Code {responseStatus} for {requestMethod} {requestPath}");
});


// ============================================================
// CRUD ENDPOINTS (SECURED BY THE PIPELINE)
// ============================================================

// GET: Retrieve all users
app.MapGet("/api/users", async () =>
{
    return await Task.FromResult(Results.Ok(users));
})
.WithName("GetAllUsers")
.WithOpenApi();

// GET: Retrieve user by ID
app.MapGet("/api/users/{id:int}", async (int id) =>
{
    if (id <= 0) return Results.BadRequest(new { Message = "ID must be greater than zero." });

    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null) return Results.NotFound(new { Message = $"User with ID {id} not found." });

    return await Task.FromResult(Results.Ok(user));
})
.WithName("GetUserById")
.WithOpenApi();

// POST: Add a new user with validation
app.MapPost("/api/users", async (User newUser) =>
{
    if (string.IsNullOrWhiteSpace(newUser.Name) || string.IsNullOrWhiteSpace(newUser.Email))
    {
        return Results.BadRequest(new { Message = "Name and Email are required." });
    }

    if (!new EmailAddressAttribute().IsValid(newUser.Email))
    {
        return Results.BadRequest(new { Message = "Invalid email format." });
    }

    newUser.Id = users.Count > 0 ? users.Max(u => u.Id) + 1 : 1;
    users.Add(newUser);

    return await Task.FromResult(Results.Created($"/api/users/{newUser.Id}", newUser));
})
.WithName("CreateUser")
.WithOpenApi();

// PUT: Update an existing user
app.MapPut("/api/users/{id:int}", async (int id, User updatedUser) =>
{
    var existingUser = users.FirstOrDefault(u => u.Id == id);
    if (existingUser is null) return Results.NotFound(new { Message = $"User {id} not found." });

    if (string.IsNullOrWhiteSpace(updatedUser.Name) || string.IsNullOrWhiteSpace(updatedUser.Email))
    {
        return Results.BadRequest(new { Message = "Fields cannot be empty." });
    }

    existingUser.Name = updatedUser.Name;
    existingUser.Email = updatedUser.Email;
    existingUser.Role = updatedUser.Role;

    return await Task.FromResult(Results.Ok(existingUser));
})
.WithName("UpdateUser")
.WithOpenApi();

// DELETE: Remove a user
app.MapDelete("/api/users/{id:int}", async (int id) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null) return Results.NotFound(new { Message = $"User {id} not found." });

    users.Remove(user);
    return await Task.FromResult(Results.Ok(new { Message = $"User {id} deleted successfully." }));
})
.WithName("DeleteUser")
.WithOpenApi();

app.Run();

// Data Model Structure
public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
}