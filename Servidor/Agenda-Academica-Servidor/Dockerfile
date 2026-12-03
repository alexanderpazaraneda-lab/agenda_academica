FROM python:3.12-slim
WORKDIR /srv/agenda
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt && useradd --system --create-home agenda && mkdir /datos && chown agenda /datos
COPY . .
USER agenda
ENV BIND=0.0.0.0 PORT=8765 AGENDA_DB=/datos/agenda.sqlite3 PYTHONDONTWRITEBYTECODE=1
CMD ["python","gestionar.py","servir"]
