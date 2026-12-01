const input = document.querySelector("[data-suggest]")
if (input) {
  const list = document.getElementById("suggest-list")
  const url = input.dataset.suggestUrl
  let timer = 0

  const close = () => {
    list.hidden = true
    input.setAttribute("aria-expanded", "false")
  }

  const choose = (symbol) => {
    input.value = symbol
    close()
    input.form?.requestSubmit()
  }

  const render = (items) => {
    list.replaceChildren()
    if (!items.length) {
      close()
      return
    }

    items.forEach((item) => {
      const option = document.createElement("li")
      option.setAttribute("role", "option")
      option.tabIndex = 0
      option.textContent = `${item.symbol} · ${item.name}`
      option.addEventListener("click", () => choose(item.symbol))
      option.addEventListener("keydown", (event) => {
        if (event.key === "Enter") {
          choose(item.symbol)
        }
      })
      list.append(option)
    })
    list.hidden = false
    input.setAttribute("aria-expanded", "true")
  }

  input.addEventListener("input", () => {
    window.clearTimeout(timer)
    const query = input.value.trim()
    if (query.length < 1) {
      close()
      return
    }

    timer = window.setTimeout(async () => {
      const response = await fetch(`${url}?q=${encodeURIComponent(query)}`)
      if (!response.ok) {
        return
      }

      render(await response.json())
    }, 200)
  })

  document.addEventListener("click", (event) => {
    if (!input.closest(".suggest").contains(event.target)) {
      close()
    }
  })
}
