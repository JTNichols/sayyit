export function createObserver(dotnet) {
    const observer = new IntersectionObserver(entries => {
        if (entries.some(entry => entry.isIntersecting)) {
            observer.disconnect();
            dotnet.invokeMethodAsync("OnFeedVisibleAsync").catch(error => console.error("Feed loading failed.", error));
        }
    }, { rootMargin: "300px" });

    return {
        observe(element) {
            observer.disconnect();
            observer.observe(element);
        },
        disconnect() {
            observer.disconnect();
        }
    };
}
