FROM python:3.12-alpine
WORKDIR /app
RUN adduser -D -u 10001 proxyuser
COPY proxy.py .
ENV PYTHONUNBUFFERED=1
EXPOSE 4444
USER proxyuser
CMD ["python", "proxy.py"]
