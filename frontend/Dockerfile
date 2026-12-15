FROM nginx:alpine
COPY frontend/nginx.conf /etc/nginx/conf.d/default.conf
COPY deployment/portfolio.locations.conf /etc/nginx/portfolio.locations.conf
COPY deployment/portfolio.security.conf /etc/nginx/portfolio.security.conf
COPY frontend/public/ /usr/share/nginx/html/
RUN sed -i '/^user /d; s@/var/run/nginx.pid@/tmp/nginx.pid@; s@/run/nginx.pid@/tmp/nginx.pid@' /etc/nginx/nginx.conf \
    && chown -R nginx:nginx /var/cache/nginx
USER nginx
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=3s CMD wget --quiet --spider http://localhost:8080/portfolio/index.html || exit 1
ENTRYPOINT ["nginx", "-g", "daemon off;"]
