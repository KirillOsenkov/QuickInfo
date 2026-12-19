using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using QuickInfo.Controllers;

namespace QuickInfo
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddControllers();
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseDefaultFiles();
            app.UseStaticFiles(new StaticFileOptions
            {
                // Without this header a browser uses its copy of the page, the script and
                // the stylesheet for some time after a deployment without asking the server.
                // With it the browser asks every time, and an unchanged file is not sent again.
                OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache"
            });

            app.UseRouting();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();

                // The description that lets a browser add the site as a search engine. It has the
                // address of the site, which is the address of the request: the site answers at
                // several addresses.
                endpoints.MapGet(OpenSearch.Path, async context =>
                {
                    var request = context.Request;

                    // a proxy in front of the server passes the scheme of the original request in this header
                    var scheme = request.Headers["X-Forwarded-Proto"].ToString();
                    if (scheme != "http" && scheme != "https")
                    {
                        scheme = request.Scheme;
                    }

                    context.Response.ContentType = OpenSearch.ContentType;
                    context.Response.Headers.CacheControl = "no-cache";
                    await context.Response.WriteAsync(OpenSearch.GetDescription(scheme, request.Host.Value));
                });
            });

            // The engine is created and one query is answered while the server starts.
            // Otherwise this is done during the first query, which then takes much longer.
            // The second query loads the Chinese dictionary and its lists of words by pinyin and by meaning.
            Task.Run(() =>
            {
                AnswersController.Instance.GetResults(new WebQuery("1"));
                AnswersController.Instance.GetResults(new WebQuery("ni hao"));
            });

            // The exchange rates are downloaded while the server starts, so that the first
            // currency query does not wait for them. Not on a developer's computer and not
            // in the tests, where the server is started many times.
            if (!env.IsDevelopment())
            {
                Task.Run(() => ExchangeRates.Instance);
            }
        }
    }
}
