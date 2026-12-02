const tradeStack = document.querySelector("[data-trade-chart]")
if (tradeStack) {
  const payload = tradeStack.querySelector(".chart-points")
  const points = payload ? JSON.parse(payload.textContent || "[]") : []
  const chart = tradeStack.querySelector(".chart-cashflow")
  const tip = tradeStack.querySelector(".chart-tip")
  const crosshair = chart.querySelector(".crosshair")
  const hoverDot = chart.querySelector(".hover-dot")
  const markers = [...chart.querySelectorAll(".trade-marker")]
  const width = Number(chart.dataset.width)

  const hide = () => {
    tip.hidden = true
    crosshair.setAttribute("hidden", "")
    hoverDot.setAttribute("hidden", "")
    markers.forEach((marker) => marker.classList.remove("is-hot"))
  }

  const show = (point, index) => {
    tip.hidden = false
    crosshair.removeAttribute("hidden")
    hoverDot.removeAttribute("hidden")
    crosshair.setAttribute("x1", point.x)
    crosshair.setAttribute("x2", point.x)
    hoverDot.setAttribute("cx", point.x)
    hoverDot.setAttribute("cy", point.y)
    markers.forEach((marker, markerIndex) => marker.classList.toggle("is-hot", markerIndex === index))

    tip.querySelector("[data-tip-date]").textContent = point.date
    tip.querySelector("[data-tip-side]").textContent = point.side
    tip.querySelector("[data-tip-symbol]").textContent = point.symbol
    tip.querySelector("[data-tip-quantity]").textContent = point.quantity
    tip.querySelector("[data-tip-price]").textContent = point.unitPrice
    tip.querySelector("[data-tip-notional]").textContent = point.notional
    const balance = tip.querySelector("[data-tip-balance]")
    balance.textContent = point.balance
    balance.className = point.rise ? "up" : "down"
  }

  const nearest = (clientX) => {
    const rect = chart.getBoundingClientRect()
    const viewX = ((clientX - rect.left) / rect.width) * width
    let best = 0
    let bestDistance = Infinity
    points.forEach((point, index) => {
      const distance = Math.abs(point.x - viewX)
      if (distance < bestDistance) {
        best = index
        bestDistance = distance
      }
    })
    return best
  }

  const placeTip = (clientX, clientY) => {
    const bounds = tradeStack.getBoundingClientRect()
    let left = clientX - bounds.left + 16
    let top = clientY - bounds.top - 16
    if (left + tip.offsetWidth > bounds.width - 8) {
      left = clientX - bounds.left - tip.offsetWidth - 16
    }
    if (left < 8) {
      left = 8
    }
    if (top + tip.offsetHeight > bounds.height - 8) {
      top = bounds.height - tip.offsetHeight - 8
    }
    if (top < 8) {
      top = 8
    }
    tip.style.left = `${left}px`
    tip.style.top = `${top}px`
  }

  tradeStack.addEventListener("mousemove", (event) => {
    if (!points.length) {
      return
    }

    const index = nearest(event.clientX)
    show(points[index], index)
    placeTip(event.clientX, event.clientY)
  })
  tradeStack.addEventListener("mouseleave", hide)
}
