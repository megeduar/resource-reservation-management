using Bookings.Realtime;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRealtime(builder.Configuration);
var app = builder.Build();
app.UseRealtimeEndpoints();
app.Run();
