# Ombi on Alpine

Run the standalone linux/amd64 image as UID and GID 1000. Persist /config and give this user write access to the volume. Use one volume per instance. 

```sh
podman run -d --name ombi --cap-drop=all --security-opt=no-new-privileges \
  -v ombi-config:/config:U -p 127.0.0.1:5000:5000 ghcr.io/rdehne1607/ombi:media-alpine
```

Finish setup at http://127.0.0.1:5000/ before exposing the service. Use /media-settings for storage and OAuth. The settings key is under /config/media-native/Ombi/admin.key. See [storage and OAuth](../STORAGE.md) for configuration and limitations. Keep databases local.

To rebuild from the committed checkout, run `bash alpine-media/build.sh` with rootless Podman, Bash, GNU tar, Git, curl, OpenSSL, Node 24, npm and Yarn Classic. The build script uses a temporary Alpine compiler container. The final image starts the application directly.

## Separate user and administrator listeners

The image sets `OMBI_ADMIN_PORT=5001`. Expose the ordinary port 5000 for users.
Send only trusted LAN or VPN traffic to 5001. Terminate TLS on the two ingress
routes and restrict direct access to the pod. Complete the wizard on the private
host first. Both listeners share one database and the usual Ombi authentication.

The server checks the accepted socket, limits public MVC operations, blocks
administrator sessions and API keys there, and reserves setup, integration
settings, Swagger and user management for the private listener. The SPA checks
`GET /interface/admin` before loading management routes. This endpoint returns
`false` on 5000 and `true` on 5001. A forwarded port header cannot change it.
Outside the image, leaving the variable unset preserves single-listener behavior.
