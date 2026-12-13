using System.Net;
using Microsoft.Extensions.Configuration;

namespace OrderPro.Modules.Customers.Presentation.Me;

internal sealed class NeshanStoreMap : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("me/stores/neshan-map", (IConfiguration configuration) =>
        {
            string? key = configuration["NESHAN_MAP_API_KEY"] ?? configuration["Neshan:MapApiKey"];
            return string.IsNullOrWhiteSpace(key) || !key.StartsWith("web.", StringComparison.Ordinal)
                ? Results.Content(UnavailableHtml, "text/html; charset=utf-8", statusCode: StatusCodes.Status503ServiceUnavailable)
                : Results.Content(Html.Replace("__MAP_KEY__", WebUtility.HtmlEncode(key), StringComparison.Ordinal),
                    "text/html; charset=utf-8");
        }).AllowAnonymous().ExcludeFromDescription().HasApiVersion(ApiVersions.V1);
    }

    private const string UnavailableHtml = """
        <!doctype html><html lang="fa"><meta charset="utf-8"><body>
        <p>نقشه در دسترس نیست.</p>
        <script>window.parent.postMessage({kind: "neshan-error"}, "*");</script>
        </body></html>
        """;

    private const string Html = """
        <!doctype html>
        <html lang="fa"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>نقشه نشان</title>
        <link rel="stylesheet" href="https://static.neshan.org/sdk/leaflet/1.4.0/leaflet.css">
        <style>html,body,#map{height:100%;margin:0}.vertex{width:12px;height:12px;border:2px solid white;
        background:#552ec4;border-radius:50%;box-shadow:0 0 2px #111}</style>
        </head><body data-key="__MAP_KEY__"><div id="map"></div>
        <script src="https://static.neshan.org/sdk/leaflet/1.4.0/leaflet.js"></script>
        <script>
        const send = (data) => {
          if (window.ReactNativeWebView) window.ReactNativeWebView.postMessage(JSON.stringify(data));
          else window.parent.postMessage(data, "*");
        };
        try {
          const map = new L.Map("map", {key: document.body.dataset.key, maptype: "dreamy",
            poi: true, traffic: false, center: [35.6892, 51.3890], zoom: 12});
          const layers = L.layerGroup().addTo(map);
          const icon = L.divIcon({className: "vertex", iconSize: [12, 12], iconAnchor: [6, 6]});
          let outline = [], neighbors = [], polygon = false, editable = true, centered = false;
          const pair = (p) => [p.latitude, p.longitude];
          const point = (ll) => ({latitude: ll.lat, longitude: ll.lng});
          const redraw = () => {
            layers.clearLayers();
            neighbors.forEach(({points, name}, index) => {
              const label = document.createElement("span");
              label.textContent = name;
              L.polygon(points.map(pair), {color: `hsl(${index * 137.5 % 360} 70% 35%)`})
                .bindTooltip(label, {sticky: true})
                .addTo(layers);
            });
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
            if (event.source !== window.parent || event.data?.kind !== "neshan-render") return;
            polygon = event.data.mode === "polygon";
            editable = event.data.editable !== false;
            outline = Array.isArray(event.data.points) ? event.data.points.slice(0,200) : [];
            neighbors = Array.isArray(event.data.neighbors) ? event.data.neighbors : [];
            redraw();
            const all = outline.length ? outline : neighbors.flatMap((shape) => shape.points);
            if (!centered && all.length) {
              centered = true;
              map.fitBounds(all.map(pair), {maxZoom: 15, padding: [20, 20]});
            }
          });
          map.on("click", (event) => {
            if (!editable || (polygon && outline.length >= 200)) return;
            outline = polygon ? [...outline, point(event.latlng)] : [point(event.latlng)];
            redraw();
            send({kind: "neshan-change", points: outline});
          });
          send({kind: "neshan-ready"});
        } catch {
          send({kind: "neshan-error"});
          document.getElementById("map").textContent = "نقشه در دسترس نیست.";
        }
        </script></body></html>
        """;
}
