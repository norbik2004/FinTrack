using FinTrack.Bootstrapper.Bootstrap;
using FinTrack.Shared.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddModules(builder.Configuration, builder.Environment);
builder.Services.AddInfrastructure();

var app = builder.Build();

app.UseInfrastructure();
app.MapControllers();

app.Run();

namespace FinTrack.Bootstrapper
{
    public partial class Program;
}
