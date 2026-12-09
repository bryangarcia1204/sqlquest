#!/usr/bin/env python3
"""redis_cache.py — Patrón caché y leaderboard con Redis (Módulo 07).

Si redis-py está instalado Y hay un servidor Redis en localhost:6379,
usa el cliente real. Si no, ejecuta un MODO SIMULADO en memoria (con TTL
funcional) con la misma interfaz, para practicar el patrón sin servidor.

Demuestra:
  1. El patrón caché: consulta "cara" a la base -> se guarda en Redis con
     TTL -> siguientes consultas se sirven del caché.
  2. TTL y expiración (get con expiración simulada).
  3. Leaderboard con sorted set (ZADD / ZREVRANGE / ZRANK).

Uso: python3 -I redis_cache.py
"""
import time


# ===========================================================================
# Cliente simulado (fallback en memoria con TTL)
# ===========================================================================
class RedisSimulado:
    """Mini-Redis educativa: strings con TTL, hashes y sorted sets."""

    def __init__(self):
        self._strings: dict = {}       # clave -> (valor, expira_en|None)
        self._hashes: dict = {}        # clave -> dict campo -> valor
        self._zsets: dict = {}         # clave -> dict miembro -> score

    # ------------------------------ strings --------------------------------
    def set(self, clave, valor, ex=None):
        expira = time.time() + ex if ex else None
        self._strings[clave] = (str(valor), expira)

    def get(self, clave):
        par = self._strings.get(clave)
        if par is None:
            return None
        valor, expira = par
        if expira is not None and time.time() > expira:
            del self._strings[clave]   # expirada: Redis la borra al leer
            return None
        return valor

    def ttl(self, clave):
        par = self._strings.get(clave)
        if par is None:
            return -2
        _, expira = par
        return -1 if expira is None else max(0, int(expira - time.time()))

    def incr(self, clave):
        valor = int(self.get(clave) or 0) + 1
        par = self._strings.get(clave)
        expira = par[1] if par else None
        self._strings[clave] = (str(valor), expira)
        return valor

    # ------------------------------- hashes --------------------------------
    def hset(self, clave, campo, valor):
        self._hashes.setdefault(clave, {})[campo] = str(valor)

    def hget(self, clave, campo):
        return self._hashes.get(clave, {}).get(campo)

    def hgetall(self, clave):
        return dict(self._hashes.get(clave, {}))

    # ----------------------------- sorted sets -----------------------------
    def zadd(self, clave, miembros):
        """miembros: dict miembro -> score; actualiza si ya existe."""
        zset = self._zsets.setdefault(clave, {})
        for miembro, score in miembros.items():
            zset[miembro] = float(score)

    def zrevrange(self, clave, inicio, fin, withscores=False):
        pares = sorted(self._zsets.get(clave, {}).items(),
                       key=lambda par: par[1], reverse=True)
        corte = pares[inicio:fin + 1]
        if withscores:
            return corte
        return [miembro for miembro, _ in corte]

    def zrank(self, clave, miembro):
        """Posición de menor a mayor (como Redis). None si no existe."""
        pares = sorted(self._zsets.get(clave, {}).items(),
                       key=lambda par: par[1])
        for i, (m, _) in enumerate(pares):
            if m == miembro:
                return i
        return None


# ===========================================================================
# Demostración del patrón caché
# ===========================================================================
def consulta_cara(segundos: float) -> str:
    """Simula una consulta lenta a la base de datos."""
    time.sleep(segundos)
    return f"resultado calculado en {segundos} s a las {time.strftime('%H:%M:%S')}"


def demo_cache(r) -> None:
    print("\n=== 1) Patrón caché (check-then-set) ===")
    CLAVE = "cache:ventas:2025"
    r.set(CLAVE, consulta_cara(1.0), ex=60)   # primera vez: lenta
    t0 = time.time()
    valor = r.get(CLAVE)                      # siguientes: instantáneas
    print(f"  Primera consulta: ~1.0 s (calculada). Guardada con TTL 60 s.")
    t1 = time.time()
    valor = r.get(CLAVE)
    print(f"  Segunda consulta desde caché: {(time.time() - t1) * 1000:.3f} ms -> {valor}")
    print(f"  TTL restante: {r.ttl(CLAVE)} s")

    print("\n=== 2) Expiración (TTL corto para la demo) ===")
    r.set("cache:sesion", "datos-de-sesion", ex=2)
    print("  Recién creado:", r.get("cache:sesion"))
    time.sleep(3)
    print("  Tras 3 s (TTL era 2):", r.get("cache:sesion"), "-> expirada, Redis la borra")

    print("\n=== 3) Contador con INCR ===")
    for _ in range(3):
        r.incr("visitas:home")
    print("  visitas:home =", r.get("visitas:home"))

    print("\n=== 4) Sesión en un HASH ===")
    r.hset("sesion:123", "usuario", "ana")
    r.hset("sesion:123", "rol", "vendedora")
    print("  HGETALL sesion:123 =", r.hgetall("sesion:123"))


def demo_leaderboard(r) -> None:
    print("\n=== 5) Leaderboard con sorted set ===")
    r.zadd("leaderboard", {"ana": 9500, "luis": 12000, "maria": 8800,
                           "diego": 15000, "sofia": 11000})
    print("  Top 5 (ZREVRANGE 0 4 WITHSCORES):")
    for i, (miembro, score) in enumerate(r.zrevrange("leaderboard", 0, 4, True), 1):
        print(f"   {i}. {miembro:8s} {score:.0f} puntos")
    print("  RANK de maria (desde abajo):", r.zrank("leaderboard", "maria"))


def main() -> None:
    r = None
    try:
        import redis  # type: ignore
        cliente = redis.Redis(host="localhost", port=6379,
                              decode_responses=True, socket_timeout=2)
        cliente.ping()  # lanza si no hay servidor
        r = cliente
        print("redis-py instalado y servidor Redis accesible (modo REAL).")
    except Exception:
        r = RedisSimulado()
        print("Sin servidor Redis disponible (redis-py no instalado o "
              "servidor parado). MODO SIMULADO en memoria con la misma "
              "interfaz que redis-py.")
    demo_cache(r)
    demo_leaderboard(r)


if __name__ == "__main__":
    main()
