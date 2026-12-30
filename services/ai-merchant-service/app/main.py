import os
from pathlib import Path
from typing import List, Optional

import chromadb
import httpx
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field

BASE_DIR = Path(__file__).resolve().parent.parent
ENV_FILE = BASE_DIR / ".env"


def _load_env_file(path: Path) -> None:
    """Tu nap bien tu file .env neu chua co trong moi truong."""
    if not path.is_file():
        return
    for raw_line in path.read_text(encoding="utf-8").splitlines():
        line = raw_line.strip()
        if not line or line.startswith("#") or "=" not in line:
            continue
        key, value = line.split("=", 1)
        os.environ.setdefault(key.strip(), value.strip().strip('"').strip("'"))


_load_env_file(ENV_FILE)

app = FastAPI(title="Cronks AI Merchant Service", version="0.2.0")

# Cau hinh co ban
GEMINI_API_KEY = os.getenv("GEMINI_API_KEY", "").strip()
GEMINI_MODEL = os.getenv("GEMINI_MODEL", "gemini-3.5-flash-lite").strip()
GEMINI_URL = (
    f"https://generativelanguage.googleapis.com/v1beta/models/"
    f"{GEMINI_MODEL}:generateContent"
)
CHROMA_DIR = BASE_DIR / "chroma_db"

chroma_client = chromadb.PersistentClient(path=str(CHROMA_DIR))
collection = chroma_client.get_or_create_collection(name="cronks_rag_docs")


# Schemas
class PriceRequest(BaseModel):
    crop_name: str = Field(..., example="strawberry")
    base_price: float = Field(..., gt=0, example=50000)
    supply_qty: int = Field(..., ge=0, example=80)
    demand_qty: int = Field(..., ge=0, example=120)
    freshness_score: float = Field(1.0, ge=0.5, le=1.2, example=1.05)


class RagDocument(BaseModel):
    doc_id: str = Field(..., example="doc-1")
    text: str = Field(..., example="Dau tay Da Lat co gia nen 50,000 VND/kg.")
    source: Optional[str] = Field("internal-note", example="market-guide")


class ChatRequest(BaseModel):
    question: str = Field(..., example="Tai sao gia dau tay hom nay tang?")
    top_k: int = Field(3, ge=1, le=10)


# Endpoints
@app.get("/health")
def health_check():
    return {
        "status": "ok",
        "service": "ai-merchant-service",
        "gemini_model": GEMINI_MODEL,
        "gemini_configured": bool(GEMINI_API_KEY),
        "chroma_count": collection.count(),
    }


@app.post("/pricing/suggest")
def suggest_price(req: PriceRequest):
    """Cong thuc dinh gia dong: P = P_base * demand_factor * freshness_score."""
    ratio = (req.demand_qty + 1) / (req.supply_qty + 1)
    demand_factor = max(0.7, min(1.5, ratio))
    suggested = round(req.base_price * demand_factor * req.freshness_score, -2)
    return {
        "crop_name": req.crop_name,
        "base_price": req.base_price,
        "demand_factor": round(demand_factor, 3),
        "freshness_score": req.freshness_score,
        "suggested_price": suggested,
    }


@app.post("/rag/ingest")
def ingest_documents(docs: List[RagDocument]):
    collection.upsert(
        ids=[d.doc_id for d in docs],
        documents=[d.text for d in docs],
        metadatas=[{"source": d.source or "internal-note"} for d in docs],
    )
    return {"ingested": len(docs), "total_docs": collection.count()}


@app.post("/chat")
async def chat_with_merchant(req: ChatRequest):
    if not GEMINI_API_KEY:
        raise HTTPException(
            status_code=500,
            detail="Thieu bien moi truong GEMINI_API_KEY trong .env hoac he thong.",
        )

    results = collection.query(query_texts=[req.question], n_results=req.top_k)
    docs = results.get("documents", [[]])[0]
    context = "\n".join(f"- {d}" for d in docs) if docs else "Khong co du lieu RAG."

    prompt = (
        "Ban la AI Merchant cho du an nong trai Cronks. "
        "Tra loi ngan gon bang tieng Viet dua tren ngu canh sau:\n"
        f"{context}\n\n"
        f"Cau hoi: {req.question}"
    )

    try:
        async with httpx.AsyncClient(timeout=30.0) as client:
            resp = await client.post(
                GEMINI_URL,
                headers={"x-goog-api-key": GEMINI_API_KEY},
                json={"contents": [{"parts": [{"text": prompt}]}]},
            )
            resp.raise_for_status()
            data = resp.json()
    except httpx.HTTPStatusError as exc:
        raise HTTPException(
            status_code=502,
            detail=f"Gemini API loi HTTP {exc.response.status_code}: {exc.response.text}",
        )
    except httpx.HTTPError as exc:
        raise HTTPException(
            status_code=502,
            detail=f"Khong ket noi duoc Gemini API: {exc}",
        )

    candidates = data.get("candidates") or []
    parts = (candidates[0].get("content", {}).get("parts") or []) if candidates else []
    answer = parts[0].get("text", "") if parts else ""

    if not answer:
        raise HTTPException(
            status_code=502,
            detail="Gemini API khong tra ve noi dung phan hoi.",
        )

    return {"answer": answer, "sources_used": len(docs)}