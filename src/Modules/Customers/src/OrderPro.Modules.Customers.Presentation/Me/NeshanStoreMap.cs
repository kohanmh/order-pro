using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace OrderPro.Modules.Customers.Presentation.Me;

internal sealed partial class NeshanStoreMap : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("me/stores/neshan-map", (IConfiguration configuration, ILogger<NeshanStoreMap> logger) =>
        {
            string? key = configuration["NESHAN_MAP_API_KEY"]?.Trim();
            if (string.IsNullOrEmpty(key))
            {
                key = configuration["Neshan:MapApiKey"]?.Trim();
            }

            if (string.IsNullOrEmpty(key) || key.Length <= 4 || !key.StartsWith("web.", StringComparison.Ordinal)
                || key.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('.' or '-' or '_')))
            {
                LogUnavailable(logger, string.IsNullOrEmpty(key) ? "missing" : "invalid format");
                return Results.Content(UnavailableHtml, "text/html; charset=utf-8", statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            return Results.Content(Html.Replace("__MAP_KEY__", WebUtility.HtmlEncode(key), StringComparison.Ordinal),
                "text/html; charset=utf-8");
        }).AllowAnonymous().ExcludeFromDescription().HasApiVersion(ApiVersions.V1);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Neshan web map configuration is unavailable: {Reason}")]
    private static partial void LogUnavailable(ILogger logger, string reason);

    private const string UnavailableHtml = """
        <!doctype html><html lang="fa" dir="rtl"><meta charset="utf-8"><body>
        <p role="alert">کلید وب نقشه نشان برای این محیط تنظیم نشده یا معتبر نیست.</p>
        <script>
        const status = {kind: "neshan-not-configured"};
        const send = () => {
          if (window.ReactNativeWebView) window.ReactNativeWebView.postMessage(JSON.stringify(status));
          else window.parent.postMessage(status, "*");
        };
        window.addEventListener("message", (event) => {
          if (event.source === window.parent && event.data?.kind === "neshan-status") send();
        });
        send();
        </script>
        </body></html>
        """;

    private const string Html = """
        <!doctype html>
        <html lang="fa"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>نقشه نشان</title>
        <link rel="stylesheet" href="https://static.neshan.org/sdk/leaflet/1.4.0/leaflet.css">
        <style>html,body,#map{height:100%;margin:0}.vertex{width:12px;height:12px;border:2px solid white;
        background:#552ec4;border-radius:50%;box-shadow:0 0 2px #111}</style>
        </head><body data-key="__MAP_KEY__"><div id="map" aria-label="نقشه نشان"></div>
        <script>
        const send = (data) => {
          if (window.ReactNativeWebView) window.ReactNativeWebView.postMessage(JSON.stringify(data));
          else window.parent.postMessage(data, "*");
        };
        const container = document.getElementById("map");
        let state = "loading";
        const report = (next) => {
          if (state !== "loading") return;
          state = next;
          clearTimeout(timeout);
          send({kind: next});
          if (next === "neshan-error") container.textContent = "بارگذاری نقشه نشان ناموفق بود.";
        };
        const timeout = setTimeout(() => report("neshan-error"), 12000);
        container.addEventListener("load", (event) => {
          if (event.target.matches?.("img.leaflet-tile") && event.target.naturalWidth > 0) {
            report("neshan-ready");
          }
        }, true);
        const sdk = document.createElement("script");
        sdk.src = "https://static.neshan.org/sdk/leaflet/1.4.0/leaflet.js";
        sdk.onerror = () => report("neshan-error");
        sdk.onload = () => {
        if (state !== "loading") return;
        try {
          const map = new L.Map("map", {key: document.body.dataset.key, maptype: "dreamy",
            poi: true, traffic: false, center: [35.6892, 51.3890], zoom: 12});
          const layers = L.layerGroup().addTo(map);
          const icon = L.divIcon({className: "vertex", iconSize: [12, 12], iconAnchor: [6, 6]});
          let outline = [], published = [], neighbors = [], polygon = false, editable = true, centered = false;
          const pair = (p) => [p.latitude, p.longitude];
          const point = (ll) => ({latitude: ll.lat, longitude: ll.lng});
          const redraw = () => {
            layers.clearLayers();
            neighbors.forEach(({points, name}, index) => {
              if (points.length < 3) return;
              const label = document.createElement("span");
              label.textContent = name;
              L.polygon(points.map(pair), {color: `hsl(${index * 137.5 % 360} 70% 35%)`})
                .bindTooltip(label, {sticky: true})
                .addTo(layers);
            });
            if (polygon && published.length >= 3) {
              L.polygon(published.map(pair), {color: "#167168", dashArray: "6 4", fill: false, interactive: false})
                .addTo(layers);
            }
            if (polygon && outline.length > 1) {
              const draw = outline.length > 2 ? L.polygon : L.polyline;
              draw(outline.map(pair), {color: "#552ec4", interactive: false}).addTo(layers);
            }
            outline.forEach((p, index) => {
              const marker = L.marker(pair(p), {icon, draggable: editable}).addTo(layers);
              marker.on("dragend", () => {
                outline[index] = point(marker.getLatLng());
                redraw();
                send({kind: "neshan-change", points: outline});
              });
            });
          };
          window.addEventListener("message", (event) => {
            if (event.source !== window.parent) return;
            if (event.data?.kind === "neshan-status") {
              if (state !== "loading") send({kind: state});
              return;
            }
            if (event.data?.kind !== "neshan-render") return;
            polygon = event.data.mode === "polygon";
            editable = event.data.editable !== false;
            outline = Array.isArray(event.data.points) ? event.data.points.slice(0,200) : [];
            published = Array.isArray(event.data.published) ? event.data.published.slice(0,200) : [];
            neighbors = Array.isArray(event.data.neighbors) ? event.data.neighbors : [];
            redraw();
            const all = outline.length ? outline : neighbors.flatMap((shape) => shape.points);
            if (!centered && all.length) {
              centered = true;
              map.fitBounds(all.map(pair), {maxZoom: 15, padding: [20, 20]});
            }
          });
          map.on("click", (event) => {
            if (state !== "neshan-ready" || !editable || (polygon && outline.length >= 200)) return;
            outline = polygon ? [...outline, point(event.latlng)] : [point(event.latlng)];
            redraw();
            send({kind: "neshan-change", points: outline});
          });
        } catch {
          report("neshan-error");
        }
        };
        document.head.appendChild(sdk);
        </script></body></html>
        """;
}
