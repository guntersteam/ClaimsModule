using ClaimsModule.Application;

var builder = WebApplication.CreateBuilder(args);

// Composition root. Persistence, Infrastructure, authentication and error mapping are registered here
// once those layers are implemented (ARCHITECTURE.md, section 9).
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddControllers();

var app = builder.Build();

app.UseHttpsRedirection();
app.MapControllers();

app.Run();
