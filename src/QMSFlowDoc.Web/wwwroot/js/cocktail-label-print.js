window.printCocktailLabel = html => new Promise((resolve, reject) => {
    // Keep the page and its Blazor circuit intact. Only the label frame is printed.
    const frame = document.createElement("iframe");
    frame.title = "Etiqueta de cóctel";
    frame.setAttribute("aria-hidden", "true");
    frame.tabIndex = -1;
    frame.style.cssText = "position:fixed;left:-10000px;top:0;width:55mm;height:25mm;border:0";
    let expiry;
    const clean = () => {
        window.clearTimeout(expiry);
        frame.remove();
    };
    expiry = window.setTimeout(() => {
        clean();
        reject(new Error("No se pudo cargar la etiqueta."));
    }, 15000);
    frame.addEventListener("load", () => {
        window.clearTimeout(expiry);
        try {
            const label = frame.contentWindow;
            label.addEventListener("afterprint", clean, { once: true });
            // Some browsers do not report afterprint for a cancelled job.
            expiry = window.setTimeout(clean, 300000);
            label.focus();
            label.print();
            resolve();
        } catch (error) {
            clean();
            reject(error);
        }
    }, { once: true });
    frame.srcdoc = html;
    document.body.append(frame);
});
