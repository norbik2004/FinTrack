const form = document.querySelector("[data-trade-form]")
if (form) {
  const symbolInput = form.querySelector("[name='symbol']")
  const dateInput = form.querySelector("[name='tradedAt']")
  const priceInput = form.querySelector("[name='unitPrice']")
  const hint = form.querySelector("[data-price-hint]")
  let timer = 0
  let requestId = 0
  let lastAutoPrice = null
  let lastLoadedKey = ""
  let loadingPrice = false

  const parseDecimal = (raw) => {
    if (raw == null) {
      return NaN
    }

    let normalized = String(raw).trim().replace(/\u00A0/g, "").replace(/\s/g, "")
    if (!normalized) {
      return NaN
    }

    if (normalized.includes(",") && normalized.includes(".")) {
      const lastComma = normalized.lastIndexOf(",")
      const lastDot = normalized.lastIndexOf(".")
      normalized = lastComma > lastDot
        ? normalized.replace(/\./g, "").replace(",", ".")
        : normalized.replace(/,/g, "")
    } else if (normalized.includes(",")) {
      normalized = normalized.replace(",", ".")
    }

    const value = Number(normalized)
    return Number.isFinite(value) ? value : NaN
  }

  const normalizeDecimalInput = (input) => {
    if (!input) {
      return
    }

    const value = parseDecimal(input.value)
    if (Number.isFinite(value)) {
      input.value = String(value)
    }
  }

  const parseTradeDate = (value) => {
    if (!value) {
      return null
    }

    const match = /^(\d{4}-\d{2}-\d{2})/.exec(value)
    return match ? match[1] : null
  }

  const setHint = (text, isError = false) => {
    if (!hint) {
      return
    }

    hint.textContent = text
    hint.classList.toggle("warning", isError)
    hint.classList.toggle("notice", !isError)
  }

  const fillPrice = (price, sessionDate) => {
    const numeric = parseDecimal(price)
    if (!Number.isFinite(numeric) || numeric <= 0) {
      if (!(parseDecimal(priceInput.value) > 0)) {
        priceInput.value = ""
      }
      lastAutoPrice = null
      setHint(`Sesja ${sessionDate} nie ma poprawnej ceny — wpisz ją ręcznie.`, true)
      return
    }

    priceInput.value = numeric.toFixed(4)
    lastAutoPrice = numeric
    setHint(`Cena z sesji ${sessionDate} (możesz zmienić).`)
  }

  const loadPrice = async (force = false) => {
    const symbol = symbolInput.value.trim().toUpperCase()
    const date = parseTradeDate(dateInput.value)
    if (!symbol || !date) {
      setHint("Podaj symbol i datę, żeby zaciągnąć cenę z sesji.")
      return
    }

    const key = `${symbol}|${date}`
    const currentPrice = parseDecimal(priceInput.value)
    if (!force && key === lastLoadedKey && currentPrice > 0) {
      return
    }

    const currentId = ++requestId
    loadingPrice = true
    setHint("Pobieranie ceny z wybranej daty…")
    try {
      const response = await fetch(`/markets/${encodeURIComponent(symbol)}/close?date=${encodeURIComponent(date)}`)
      if (currentId !== requestId) {
        return
      }

      if (!response.ok) {
        const payload = await response.json().catch(() => null)
        lastAutoPrice = null
        if (!(parseDecimal(priceInput.value) > 0)) {
          priceInput.value = ""
          setHint(payload?.message || "Nie udało się pobrać ceny dla tej daty — wpisz ją ręcznie.", true)
        } else {
          setHint(payload?.message || "Nie udało się odświeżyć ceny — zostawiam wpisaną wartość.", true)
        }
        return
      }

      const payload = await response.json()
      fillPrice(payload.close, payload.sessionDate)
      lastLoadedKey = key
    } catch {
      if (currentId === requestId) {
        lastAutoPrice = null
        if (!(parseDecimal(priceInput.value) > 0)) {
          priceInput.value = ""
          setHint("Błąd sieci przy pobieraniu ceny — wpisz ją ręcznie.", true)
        } else {
          setHint("Błąd sieci przy pobieraniu ceny — zostawiam wpisaną wartość.", true)
        }
      }
    } finally {
      if (currentId === requestId) {
        loadingPrice = false
      }
    }
  }

  const scheduleLoad = (force = true) => {
    if (force) {
      lastAutoPrice = null
      lastLoadedKey = ""
    }

    window.clearTimeout(timer)
    timer = window.setTimeout(() => loadPrice(force), 200)
  }

  form.addEventListener("submit", (event) => {
    normalizeDecimalInput(form.querySelector("[name='quantity']"))
    normalizeDecimalInput(priceInput)
    normalizeDecimalInput(form.querySelector("[name='fee']"))

    const price = parseDecimal(priceInput.value)
    if (loadingPrice && !(price > 0)) {
      event.preventDefault()
      setHint("Poczekaj na zaciągnięcie ceny z daty.", true)
      return
    }

    if (!Number.isFinite(price) || price <= 0) {
      event.preventDefault()
      setHint("Cena musi być większa od zera — poczekaj na zaciągnięcie albo wpisz ją ręcznie.", true)
      priceInput.focus()
    }
  })

  symbolInput.addEventListener("change", () => scheduleLoad(true))
  symbolInput.addEventListener("blur", () => scheduleLoad(true))
  dateInput.addEventListener("change", () => scheduleLoad(true))
  dateInput.addEventListener("input", () => scheduleLoad(true))
  symbolInput.addEventListener("input", () => {
    if (symbolInput.value.trim().length >= 1) {
      scheduleLoad(true)
    }
  })

  if (symbolInput.value.trim() && dateInput.value) {
    scheduleLoad(true)
  } else {
    setHint("Podaj symbol i datę, żeby zaciągnąć cenę z sesji.")
  }
}
