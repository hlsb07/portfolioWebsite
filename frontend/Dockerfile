FROM nginx:alpine
COPY frontend/nginx.conf /etc/nginx/conf.d/default.conf
# Same paths as on the homeserver nginx, so the location template is used unchanged.
COPY deployment/portfolio.locations.conf /etc/nginx/conf.d/portfolio/portfolio.locations.conf
COPY deployment/portfolio.security.conf /etc/nginx/conf.d/portfolio/portfolio.security.conf
COPY frontend/public/ /var/www/portfolio/
RUN sed -i '/^user /d; s@/var/run/nginx.pid@/tmp/nginx.pid@; s@/run/nginx.pid@/tmp/nginx.pid@' /etc/nginx/nginx.conf \
    && chown -R nginx:nginx /var/cache/nginx
USER nginx
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=3s CMD wget --quiet --spider http://127.0.0.1:8080/portfolio/index.html || exit 1
ENTRYPOINT ["nginx", "-g", "daemon off;"]
