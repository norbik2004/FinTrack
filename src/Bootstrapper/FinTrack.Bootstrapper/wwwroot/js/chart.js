const stack = document.querySelector("[data-chart]")
if (stack) {
  const payload = stack.querySelector(".chart-points")
  const points = payload ? JSON.parse(payload.textContent || "[]") : []
  const price = stack.querySelector(".chart-price")
  const volume = stack.querySelector(".chart-volume")
  const tip = stack.querySelector(".chart-tip")
  const priceLine = price.querySelector(".crosshair")
  const volumeLine = volume.querySelector(".crosshair")
  const dot = price.querySelector(".hover-dot")
  const bars = [...volume.querySelectorAll(".bar")]
  const width = Number(price.dataset.width)

  const hide = () => {
    tip.hidden = true
    priceLine.setAttribute("hidden", "")
    volumeLine.setAttribute("hidden", "")
    dot.setAttribute("hidden", "")
    bars.forEach((bar) => bar.classList.remove("is-hot"))
  }

  const show = (point, index) => {
    tip.hidden = false
    priceLine.removeAttribute("hidden")
    volumeLine.removeAttribute("hidden")
    dot.removeAttribute("hidden")
    priceLine.setAttribute("x1", point.x)
    priceLine.setAttribute("x2", point.x)
    volumeLine.setAttribute("x1", point.x)
    volumeLine.setAttribute("x2", point.x)
    dot.setAttribute("cx", point.x)
    dot.setAttribute("cy", point.y)
    bars.forEach((bar, barIndex) => bar.classList.toggle("is-hot", barIndex === index))
    tip.querySelector("[data-tip-date]").textContent = point.date
    tip.querySelector("[data-tip-close]").textContent = point.close
    tip.querySelector("[data-tip-ohlc]").textContent = `${point.open} · ${point.high} · ${point.low}`
    tip.querySelector("[data-tip-volume]").textContent = point.volume
    const change = tip.querySelector("[data-tip-change]")
    change.textContent = point.change
    change.className = point.change === "—" ? "" : point.rise ? "up" : "down"
  }

  const nearest = (clientX) => {
    const rect = price.getBoundingClientRect()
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
    const bounds = stack.getBoundingClientRect()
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

  stack.addEventListener("mousemove", (event) => {
    if (!points.length) {
      return
    }

    const index = nearest(event.clientX)
    show(points[index], index)
    placeTip(event.clientX, event.clientY)
  })
  stack.addEventListener("mouseleave", hide)
}
