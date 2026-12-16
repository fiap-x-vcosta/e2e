FROM python:3.12-alpine
WORKDIR /app
COPY proxy.py .
ENV PYTHONUNBUFFERED=1
EXPOSE 4444
CMD ["python", "proxy.py"]
